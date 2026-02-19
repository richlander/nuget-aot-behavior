# NuGet Official Client Libraries: Native AOT Compatibility Report

## Summary

The official NuGet client libraries (`NuGet.Protocol`, `NuGet.Packaging`) are **not compatible with Native AOT**. The root cause is their dependency on `Newtonsoft.Json`, which uses reflection-based deserialization that Native AOT trims away. This affects core operations including package search, download, and metadata reading.

## Background

[dotnet-inspect](https://github.com/richlander/dotnet-inspect) is a .NET CLI tool that inspects NuGet packages and .NET libraries. It [publishes as a Native AOT binary](https://github.com/richlander/dotnet-inspect/blob/main/src/dotnet-inspect/dotnet-inspect.csproj) and implements custom NuGet API clients using `HttpClient` and `System.Text.Json` rather than the official NuGet client libraries. The only NuGet package it references is [`NuGet.Versioning`](https://github.com/richlander/dotnet-inspect/blob/main/src/DotnetInspector.Packages/DotnetInspector.Packages.csproj).

To test whether this avoidance of official libraries is necessary, we built [nuget-aot](https://github.com/richlander/nuget-aot) — a minimal tool that exercises five core NuGet operations using the official packages.

## Test Tool

`nuget-aot` is a .NET 11.0 console app with five subcommands:

| Command | NuGet Package | Operation |
|---------|--------------|-----------|
| `version` | `NuGet.Versioning` | Parse/compare version strings, evaluate version ranges |
| `search` | `NuGet.Protocol` | Search nuget.org via `PackageSearchResource` |
| `download` | `NuGet.Protocol` | Download .nupkg via `FindPackageByIdResource` |
| `metadata` | `NuGet.Packaging` | Read .nuspec via `PackageArchiveReader` / `NuspecReader` |
| `deps` | `NuGet.Protocol` | Resolve dependency tree via `DependencyInfoResource` |

### Dependencies

Direct:

- `NuGet.Protocol` 6.13.2
- `NuGet.Packaging` 6.13.2
- `NuGet.Versioning` 6.13.2
- `System.CommandLine` 2.0.0-beta5

Transitive (pulled in by NuGet libraries):

- **`Newtonsoft.Json` 13.0.3** — not used by `dotnet-inspect`
- `NuGet.Common` 6.13.2
- `NuGet.Configuration` 6.13.2
- `NuGet.Frameworks` 6.13.2
- `System.Security.Cryptography.Pkcs` 6.0.4
- `System.Security.Cryptography.ProtectedData` 4.4.0

## Results

### JIT Mode Baseline

All five commands work correctly:

```
$ dotnet run -- version 8.0.5-preview.2 --compare 8.0.4
Parsed version: 8.0.5-preview.2
  8.0.5-preview.2 > 8.0.4

$ dotnet run -- search "Newtonsoft.Json" --take 3
Newtonsoft.Json 13.0.4 ...
Found 3 result(s) for 'Newtonsoft.Json'.

$ dotnet run -- download NuGet.Versioning 6.13.2
Downloaded to: /tmp/nuget-aot-downloads/NuGet.Versioning.6.13.2.nupkg
Size: 139,196 bytes

$ dotnet run -- metadata System.Text.Json 9.0.3
Package:     System.Text.Json
Version:     9.0.3
Authors:     Microsoft
Dependency groups (4): ...

$ dotnet run -- deps NuGet.Protocol 6.13.2 --framework net8.0
NuGet.Protocol 6.13.2
  NuGet.Packaging 6.13.2
    NuGet.Configuration 6.13.2
    NuGet.Versioning 6.13.2
    Newtonsoft.Json 13.0.3
    ...
```

### AOT Build

Publishing with `PublishAot=true` and `TreatWarningsAsErrors=true` **fails with 4 trim/AOT warnings** promoted to errors:

```
Newtonsoft.Json.dll : error IL2104: Assembly 'Newtonsoft.Json' produced trim warnings.
Newtonsoft.Json.dll : error IL3053: Assembly 'Newtonsoft.Json' produced AOT analysis warnings.
NuGet.Configuration.dll : error IL2104: Assembly 'NuGet.Configuration' produced trim warnings.
NuGet.Protocol.dll : error IL2104: Assembly 'NuGet.Protocol' produced trim warnings.
```

With `TreatWarningsAsErrors=false`, the native binary compiles (17 MB ELF binary).

### AOT Runtime

| Command | Result | Details |
|---------|--------|---------|
| `version` | ✅ **Pass** | Uses `NuGet.Versioning` only — no `Newtonsoft.Json` dependency |
| `deps` | ✅ **Pass** | `DependencyInfoResource` avoids the broken deserialization paths |
| `search` | ❌ **Crash** | `JsonSerializationException`: can't find constructor for `PackageSearchMetadata` |
| `download` | ❌ **Crash** | `JsonSerializationException`: can't find constructor for `RepositoryCertificateInfo` |
| `metadata` | ❌ **Crash** | Same `RepositoryCertificateInfo` failure (downloads package first) |

### Failure Details

All three runtime failures share the same root cause — `Newtonsoft.Json` reflection-based constructor discovery:

```
Newtonsoft.Json.JsonSerializationException: Unable to find a constructor to use
for type NuGet.Protocol.PackageSearchMetadata. A class should either have a
default constructor, one constructor with arguments or a constructor marked with
the JsonConstructor attribute.
```

```
Newtonsoft.Json.JsonSerializationException: Unable to find a constructor to use
for type NuGet.Protocol.RepositoryCertificateInfo. A class should either have a
default constructor, one constructor with arguments or a constructor marked with
the JsonConstructor attribute.
```

`Newtonsoft.Json` uses `System.Reflection` to discover constructors at runtime. Native AOT trims unreferenced metadata, so the constructors that `Newtonsoft.Json` expects to find via reflection are no longer discoverable.

## Analysis

### Why `NuGet.Versioning` works

`NuGet.Versioning` is a pure computation library (parsing, comparison, range evaluation) with no I/O, no serialization, and no reflection. It is fully AOT-compatible.

### Why `NuGet.Protocol` fails

`NuGet.Protocol` uses `Newtonsoft.Json` to deserialize NuGet V3 API responses. Key types like `PackageSearchMetadata` and `RepositoryCertificateInfo` are deserialized via reflection-based constructor discovery, which breaks under AOT trimming.

The `deps` command happens to work because `DependencyInfoResource` uses a different code path that doesn't trigger the problematic `Newtonsoft.Json` deserialization.

### Why `dotnet-inspect` avoids this

[dotnet-inspect](https://github.com/richlander/dotnet-inspect) implements its own NuGet API clients using:

- **`System.Text.Json`** (with source generators where needed) instead of `Newtonsoft.Json`
- **Direct `HttpClient` calls** to the NuGet V3 flat-container and search APIs
- **Custom response parsing** that doesn't rely on reflection

This approach requires more code but produces a fully AOT-compatible tool. The only NuGet package dependency is `NuGet.Versioning` (which works fine, as confirmed above).

### Additional dependency overhead

Using the official NuGet client libraries adds dependencies that `dotnet-inspect` avoids entirely:

| Dependency | AOT Impact | Notes |
|-----------|-----------|-------|
| `Newtonsoft.Json` 13.0.3 | ❌ **Breaks** | Reflection-based deserialization; the primary blocker |
| `NuGet.Configuration` 6.13.2 | ⚠️ Trim warnings | Reads NuGet.config, credential providers |
| `NuGet.Protocol` 6.13.2 | ⚠️ Trim warnings | Depends on Newtonsoft.Json for all API responses |
| `System.Security.Cryptography.Pkcs` 6.0.4 | ✅ OK | Package signature verification |

## Recommendations

For the NuGet team to make the official libraries AOT-compatible, they would need to:

1. **Migrate from `Newtonsoft.Json` to `System.Text.Json`** — This is the primary blocker. All V3 API response deserialization currently goes through `Newtonsoft.Json`. Switching to `System.Text.Json` with source generators would resolve the constructor discovery issue.

2. **Add `[DynamicallyAccessedMembers]` annotations** — As a shorter-term fix, annotating the types that `Newtonsoft.Json` deserializes would preserve the necessary metadata through trimming.

3. **Mark assemblies as `IsAotCompatible`** — Currently `NuGet.Protocol`, `NuGet.Packaging`, and `NuGet.Configuration` are not marked as AOT-compatible and produce trim warnings during publish.

## Environment

- .NET SDK: 11.0.100-preview.1
- NuGet client libraries: 6.13.2
- System.CommandLine: 2.0.0-beta5
- OS: Linux x86-64
- ILC: 11.0.0-preview.1
