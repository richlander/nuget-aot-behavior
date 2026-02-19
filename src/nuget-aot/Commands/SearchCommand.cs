using System.CommandLine;
using NuGet.Common;
using NuGet.Configuration;
using NuGet.Protocol;
using NuGet.Protocol.Core.Types;

namespace NugetAot.Commands;

internal static class SearchCommand
{
    private static readonly Argument<string> QueryArg = new("query") { Description = "Search term" };
    private static readonly Option<int> TakeOption = new("--take") { Description = "Number of results to return", DefaultValueFactory = _ => 10 };
    private static readonly Option<bool> PrereleaseOption = new("--prerelease") { Description = "Include prerelease packages" };

    public static Command Create()
    {
        var command = new Command("search", "Search nuget.org for packages");
        command.Arguments.Add(QueryArg);
        command.Options.Add(TakeOption);
        command.Options.Add(PrereleaseOption);

        command.SetAction(RunAsync);
        return command;
    }

    private static async Task RunAsync(ParseResult parseResult, CancellationToken cancellationToken)
    {
        string query = parseResult.GetValue(QueryArg)!;
        int take = parseResult.GetValue(TakeOption);
        bool prerelease = parseResult.GetValue(PrereleaseOption);
        var source = new PackageSource("https://api.nuget.org/v3/index.json");
        var repository = Repository.Factory.GetCoreV3(source);
        var resource = await repository.GetResourceAsync<PackageSearchResource>();

        var results = await resource.SearchAsync(
            query,
            new SearchFilter(prerelease),
            skip: 0,
            take: take,
            NullLogger.Instance,
            cancellationToken);

        int count = 0;
        foreach (var result in results)
        {
            count++;
            Console.WriteLine($"{result.Identity.Id} {result.Identity.Version}");
            if (result.Description is { Length: > 0 } desc)
            {
                string truncated = desc.Length > 100 ? desc[..100] + "..." : desc;
                Console.WriteLine($"  {truncated}");
            }
            Console.WriteLine($"  Downloads: {result.DownloadCount:N0}");
            Console.WriteLine();
        }

        Console.WriteLine($"Found {count} result(s) for '{query}'.");
    }
}
