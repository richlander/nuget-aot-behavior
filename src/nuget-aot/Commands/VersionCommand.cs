using System.CommandLine;
using NuGet.Versioning;

namespace NugetAot.Commands;

internal static class VersionCommand
{
    private static readonly Argument<string> VersionArg = new("version") { Description = "NuGet version string to parse" };
    private static readonly Option<string?> CompareOption = new("--compare") { Description = "A second version to compare against" };
    private static readonly Option<string?> RangeOption = new("--range") { Description = "A version range expression to evaluate" };

    public static Command Create()
    {
        var command = new Command("version", "Parse and compare NuGet version strings");
        command.Arguments.Add(VersionArg);
        command.Options.Add(CompareOption);
        command.Options.Add(RangeOption);

        command.SetAction(Run);
        return command;
    }

    private static void Run(ParseResult parseResult)
    {
        string versionStr = parseResult.GetValue(VersionArg)!;
        string? compareStr = parseResult.GetValue(CompareOption);
        string? rangeStr = parseResult.GetValue(RangeOption);
        if (!NuGetVersion.TryParse(versionStr, out var version))
        {
            Console.Error.WriteLine($"Error: '{versionStr}' is not a valid NuGet version.");
            return;
        }

        Console.WriteLine($"Parsed version: {version}");
        Console.WriteLine($"  Major:      {version.Major}");
        Console.WriteLine($"  Minor:      {version.Minor}");
        Console.WriteLine($"  Patch:      {version.Patch}");
        Console.WriteLine($"  IsPrerelease: {version.IsPrerelease}");
        if (version.IsPrerelease)
            Console.WriteLine($"  Release:    {version.Release}");

        if (compareStr is not null)
        {
            if (!NuGetVersion.TryParse(compareStr, out var other))
            {
                Console.Error.WriteLine($"Error: '{compareStr}' is not a valid NuGet version.");
                return;
            }

            int cmp = version.CompareTo(other);
            string relation = cmp < 0 ? "<" : cmp > 0 ? ">" : "==";
            Console.WriteLine($"\n  {version} {relation} {other}");
        }

        if (rangeStr is not null)
        {
            if (!VersionRange.TryParse(rangeStr, out var range))
            {
                Console.Error.WriteLine($"Error: '{rangeStr}' is not a valid version range.");
                return;
            }

            bool satisfies = range.Satisfies(version);
            Console.WriteLine($"\n  Range '{range}' satisfies {version}: {satisfies}");
        }
    }
}
