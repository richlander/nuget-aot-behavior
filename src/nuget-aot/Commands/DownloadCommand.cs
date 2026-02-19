using System.CommandLine;
using NuGet.Common;
using NuGet.Configuration;
using NuGet.Packaging.Core;
using NuGet.Protocol;
using NuGet.Protocol.Core.Types;
using NuGet.Versioning;

namespace NugetAot.Commands;

internal static class DownloadCommand
{
    private static readonly Argument<string> IdArg = new("id") { Description = "Package ID" };
    private static readonly Argument<string> VersionArg = new("version") { Description = "Package version" };
    private static readonly Option<string?> OutputOption = new("--output") { Description = "Output directory (defaults to temp)" };

    public static Command Create()
    {
        var command = new Command("download", "Download a .nupkg from nuget.org");
        command.Arguments.Add(IdArg);
        command.Arguments.Add(VersionArg);
        command.Options.Add(OutputOption);

        command.SetAction(RunAsync);
        return command;
    }

    private static async Task RunAsync(ParseResult parseResult, CancellationToken cancellationToken)
    {
        string id = parseResult.GetValue(IdArg)!;
        string versionStr = parseResult.GetValue(VersionArg)!;
        string? outputDir = parseResult.GetValue(OutputOption);
        if (!NuGetVersion.TryParse(versionStr, out var version))
        {
            Console.Error.WriteLine($"Error: '{versionStr}' is not a valid NuGet version.");
            return;
        }

        outputDir ??= Path.Combine(Path.GetTempPath(), "nuget-aot-downloads");
        Directory.CreateDirectory(outputDir);

        var source = new PackageSource("https://api.nuget.org/v3/index.json");
        var repository = Repository.Factory.GetCoreV3(source);
        var resource = await repository.GetResourceAsync<FindPackageByIdResource>();

        var identity = new PackageIdentity(id, version);
        var nupkgPath = Path.Combine(outputDir, $"{id}.{version}.nupkg");

        Console.WriteLine($"Downloading {identity}...");

        using var cacheContext = new SourceCacheContext();
        await using var fileStream = File.Create(nupkgPath);

        bool success = await resource.CopyNupkgToStreamAsync(
            id,
            version,
            fileStream,
            cacheContext,
            NullLogger.Instance,
            cancellationToken);

        if (success)
        {
            var fileInfo = new FileInfo(nupkgPath);
            Console.WriteLine($"Downloaded to: {nupkgPath}");
            Console.WriteLine($"Size: {fileInfo.Length:N0} bytes");
        }
        else
        {
            Console.Error.WriteLine($"Error: Failed to download {identity}.");
        }
    }
}
