using System.CommandLine;
using NugetAot.Commands;

var rootCommand = new RootCommand("NuGet AOT compatibility test tool — exercises official NuGet client libraries");

rootCommand.Add(VersionCommand.Create());
rootCommand.Add(SearchCommand.Create());
rootCommand.Add(DownloadCommand.Create());
rootCommand.Add(MetadataCommand.Create());
rootCommand.Add(DepsCommand.Create());

var config = new CommandLineConfiguration(rootCommand);
return await config.InvokeAsync(args);
