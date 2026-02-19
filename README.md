# nuget-aot

A .NET tool that exercises the **official NuGet client libraries** (`NuGet.Protocol`, `NuGet.Packaging`, `NuGet.Versioning`) to test their compatibility with **Native AOT** (`PublishAot`).

## Background

[dotnet-inspect](https://github.com/richlander/dotnet-inspect) implements custom NuGet API clients using raw `HttpClient` and `System.Text.Json`, referencing only `NuGet.Versioning` from the official packages. This tool tests the assumption that the full NuGet client stack cannot be used with Native AOT by exercising five core operations with the official libraries.

## Commands

### `version` — Parse and compare NuGet versions

Uses `NuGet.Versioning`: `NuGetVersion.Parse`, `VersionRange.Parse`, `VersionRange.Satisfies`.

```sh
nuget-aot version 8.0.5-preview.2 --compare 8.0.4 --range "[8.0.0, 9.0.0)"
```

### `search` — Search nuget.org for packages

Uses `NuGet.Protocol`: `PackageSearchResource.SearchAsync`.

```sh
nuget-aot search "Newtonsoft.Json" --take 5 --prerelease
```

### `download` — Download a .nupkg

Uses `NuGet.Protocol`: `FindPackageByIdResource.CopyNupkgToStreamAsync`.

```sh
nuget-aot download NuGet.Versioning 6.13.2 --output ./packages
```

### `metadata` — Read .nuspec metadata

Uses `NuGet.Packaging`: `PackageArchiveReader`, `NuspecReader`.

```sh
nuget-aot metadata System.Text.Json 9.0.3
```

### `deps` — Resolve dependency tree

Uses `NuGet.Protocol`: `DependencyInfoResource.ResolvePackage`.

```sh
nuget-aot deps NuGet.Protocol 6.13.2 --framework net8.0 --depth 3
```

## Dependencies

### Direct

| Package | Version | Purpose |
|---------|---------|---------|
| `NuGet.Versioning` | 6.13.2 | Version parsing and comparison |
| `NuGet.Protocol` | 6.13.2 | Feed interaction (search, download, dependency resolution) |
| `NuGet.Packaging` | 6.13.2 | Package reading (.nupkg, .nuspec) |
| `System.CommandLine` | 2.0.0-beta5 | CLI subcommands |

### Transitive (pulled in by NuGet libraries)

| Package | Version | Notes |
|---------|---------|-------|
| `Newtonsoft.Json` | 13.0.3 | **Not used by dotnet-inspect** — JSON parsing done via `System.Text.Json` |
| `NuGet.Common` | 6.13.2 | Logging abstractions |
| `NuGet.Configuration` | 6.13.2 | Source/feed configuration |
| `NuGet.Frameworks` | 6.13.2 | TFM parsing |
| `System.Security.Cryptography.Pkcs` | 6.0.4 | Package signature verification |
| `System.Security.Cryptography.ProtectedData` | 4.4.0 | Credential storage |

### Compared to dotnet-inspect

`dotnet-inspect` avoids most of these by implementing custom NuGet API clients. Its only NuGet dependency is `NuGet.Versioning`. The key additional dependencies this tool pulls in are:

- **`Newtonsoft.Json`** — The NuGet client libraries depend on `Newtonsoft.Json` rather than `System.Text.Json`. This is notable for AOT because `Newtonsoft.Json` uses extensive reflection.
- **`NuGet.Configuration`** — Reads NuGet.config files, credential providers.
- **`System.Security.Cryptography.Pkcs`** — For package signature verification.

## Building

```sh
dotnet build src/nuget-aot
dotnet run --project src/nuget-aot -- --help
```

## AOT Publishing

```sh
dotnet publish src/nuget-aot -c Release
```
