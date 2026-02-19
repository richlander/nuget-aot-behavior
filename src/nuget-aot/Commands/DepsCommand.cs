using System.CommandLine;
using NuGet.Common;
using NuGet.Configuration;
using NuGet.Frameworks;
using NuGet.Packaging.Core;
using NuGet.Protocol;
using NuGet.Protocol.Core.Types;
using NuGet.Versioning;

namespace NugetAot.Commands;

internal static class DepsCommand
{
    private static readonly Argument<string> IdArg = new("id") { Description = "Package ID" };
    private static readonly Argument<string> VersionArg = new("version") { Description = "Package version" };
    private static readonly Option<string> FrameworkOption = new("--framework") { Description = "Target framework", DefaultValueFactory = _ => "net9.0" };
    private static readonly Option<int> DepthOption = new("--depth") { Description = "Maximum resolution depth", DefaultValueFactory = _ => 3 };

    public static Command Create()
    {
        var command = new Command("deps", "Resolve dependency tree for a NuGet package");
        command.Arguments.Add(IdArg);
        command.Arguments.Add(VersionArg);
        command.Options.Add(FrameworkOption);
        command.Options.Add(DepthOption);

        command.SetAction(RunAsync);
        return command;
    }

    private static async Task RunAsync(ParseResult parseResult, CancellationToken cancellationToken)
    {
        string id = parseResult.GetValue(IdArg)!;
        string versionStr = parseResult.GetValue(VersionArg)!;
        string framework = parseResult.GetValue(FrameworkOption)!;
        int maxDepth = parseResult.GetValue(DepthOption);
        if (!NuGetVersion.TryParse(versionStr, out var version))
        {
            Console.Error.WriteLine($"Error: '{versionStr}' is not a valid NuGet version.");
            return;
        }

        var nugetFramework = NuGetFramework.Parse(framework);
        var source = new PackageSource("https://api.nuget.org/v3/index.json");
        var repository = Repository.Factory.GetCoreV3(source);
        var resource = await repository.GetResourceAsync<DependencyInfoResource>();

        using var cacheContext = new SourceCacheContext();

        Console.WriteLine($"Resolving dependencies for {id} {version} ({framework})...\n");

        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        await PrintDepsAsync(resource, id, version, nugetFramework, cacheContext, visited, indent: 0, maxDepth);
    }

    private static async Task PrintDepsAsync(
        DependencyInfoResource resource,
        string id,
        NuGetVersion version,
        NuGetFramework framework,
        SourceCacheContext cacheContext,
        HashSet<string> visited,
        int indent,
        int maxDepth)
    {
        string key = $"{id}/{version}";
        string prefix = new string(' ', indent * 2);

        if (!visited.Add(key))
        {
            Console.WriteLine($"{prefix}{id} {version} (already listed)");
            return;
        }

        Console.WriteLine($"{prefix}{id} {version}");

        if (indent >= maxDepth)
        {
            return;
        }

        var identity = new PackageIdentity(id, version);
        var info = await resource.ResolvePackage(
            identity,
            framework,
            cacheContext,
            NullLogger.Instance,
            CancellationToken.None);

        if (info?.Dependencies is null)
            return;

        foreach (var dep in info.Dependencies)
        {
            var bestVersion = dep.VersionRange.MinVersion ?? new NuGetVersion(0, 0, 0);
            await PrintDepsAsync(resource, dep.Id, bestVersion, framework, cacheContext, visited, indent + 1, maxDepth);
        }
    }
}
