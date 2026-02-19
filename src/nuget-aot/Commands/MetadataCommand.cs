using System.CommandLine;
using NuGet.Common;
using NuGet.Configuration;
using NuGet.Packaging;
using NuGet.Protocol;
using NuGet.Protocol.Core.Types;
using NuGet.Versioning;

namespace NugetAot.Commands;

internal static class MetadataCommand
{
    private static readonly Argument<string> IdArg = new("id") { Description = "Package ID" };
    private static readonly Argument<string> VersionArg = new("version") { Description = "Package version" };

    public static Command Create()
    {
        var command = new Command("metadata", "Read .nuspec metadata from a NuGet package");
        command.Arguments.Add(IdArg);
        command.Arguments.Add(VersionArg);

        command.SetAction(RunAsync);
        return command;
    }

    private static async Task RunAsync(ParseResult parseResult, CancellationToken cancellationToken)
    {
        string id = parseResult.GetValue(IdArg)!;
        string versionStr = parseResult.GetValue(VersionArg)!;
        if (!NuGetVersion.TryParse(versionStr, out var version))
        {
            Console.Error.WriteLine($"Error: '{versionStr}' is not a valid NuGet version.");
            return;
        }

        var source = new PackageSource("https://api.nuget.org/v3/index.json");
        var repository = Repository.Factory.GetCoreV3(source);
        var resource = await repository.GetResourceAsync<FindPackageByIdResource>();

        using var cacheContext = new SourceCacheContext();
        using var stream = new MemoryStream();

        Console.WriteLine($"Fetching {id} {version}...");

        bool success = await resource.CopyNupkgToStreamAsync(
            id,
            version,
            stream,
            cacheContext,
            NullLogger.Instance,
            cancellationToken);

        if (!success)
        {
            Console.Error.WriteLine($"Error: Failed to fetch {id} {version}.");
            return;
        }

        stream.Position = 0;
        using var reader = new PackageArchiveReader(stream);
        var nuspec = reader.NuspecReader;

        Console.WriteLine($"Package:     {nuspec.GetId()}");
        Console.WriteLine($"Version:     {nuspec.GetVersion()}");
        Console.WriteLine($"Authors:     {nuspec.GetAuthors()}");
        Console.WriteLine($"Description: {Truncate(nuspec.GetDescription(), 200)}");
        Console.WriteLine($"License:     {nuspec.GetMetadata().FirstOrDefault(m => m.Key == "license").Value ?? nuspec.GetLicenseUrl()}");
        Console.WriteLine($"Project URL: {nuspec.GetProjectUrl()}");
        Console.WriteLine($"Tags:        {nuspec.GetTags()}");

        var deps = nuspec.GetDependencyGroups().ToList();
        if (deps.Count > 0)
        {
            Console.WriteLine($"\nDependency groups ({deps.Count}):");
            foreach (var group in deps)
            {
                string tfm = group.TargetFramework?.GetShortFolderName() ?? "(any)";
                var packages = group.Packages.ToList();
                Console.WriteLine($"  {tfm} ({packages.Count} dependencies)");
                foreach (var dep in packages.Take(10))
                {
                    Console.WriteLine($"    {dep.Id} {dep.VersionRange}");
                }
                if (packages.Count > 10)
                    Console.WriteLine($"    ... and {packages.Count - 10} more");
            }
        }
    }

    private static string Truncate(string? s, int maxLen) =>
        s is null ? "" : s.Length <= maxLen ? s : s[..maxLen] + "...";
}
