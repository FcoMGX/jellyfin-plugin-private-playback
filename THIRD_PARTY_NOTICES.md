# Third-party notices

The installable ZIP contains `Jellyfin.Plugin.PrivatePlayback.dll`, plugin metadata and the AI-generated catalog illustration. It does not bundle third-party library binaries. At runtime it uses assemblies supplied by the exact Jellyfin 12.4.0 server and the .NET 10 shared framework.

## Compile-time Jellyfin contracts

| Package | Version | Licence declared by NuGet | Source |
| --- | --- | --- | --- |
| Jellyfin.Controller | 12.4.0 | GPL-3.0-only | <https://github.com/jellyfin/jellyfin/tree/83d0d0e7f76e23e2e085c8ff67d28b772d35967d> |
| Jellyfin.Model | 12.4.0 | GPL-3.0-only | <https://github.com/jellyfin/jellyfin/tree/83d0d0e7f76e23e2e085c8ff67d28b772d35967d> |

Their runtime assets are excluded from the plugin output. Jellyfin trademarks and project identity belong to their respective owners; this plugin is not endorsed by or part of the Jellyfin project.

## Build and test tooling

The source build uses Microsoft .NET SDK and test infrastructure, [EF Core SQLite](https://github.com/dotnet/efcore) 10.0.14 (MIT), [SQLitePCLRaw](https://github.com/ericsink/SQLitePCL.raw) (Apache-2.0), SQLite (public domain), xUnit, NSubstitute, jsdom, coverlet.collector, StyleCop.Analyzers, SerilogAnalyzer and SmartAnalyzers.MultithreadingAnalyzer under their respective upstream licences. Exact resolved versions and integrity hashes are recorded in `packages.lock.json`; these tools are not included in the installable plugin ZIP.

SonarScanner for .NET 12.2.0 is pinned as an optional repository tool under SonarSource's declared LGPL-3.0 licence and is not bundled in either plugin binary.

No third-party source code was copied into the plugin implementation.
