# Dependencies

The .NET SDK is pinned to 10.0.405. The release uses Jellyfin.Controller and Jellyfin.Model 12.4.0 with runtime assets excluded. The server supplies EF Core, ASP.NET Core and Jellyfin assemblies. The install package includes the plugin assembly, metadata and catalog image. The SQLite test provider matches Jellyfin 12.4. It is confined to the test project. The provider, jsdom, test runners, coverage tools and analyzers stay in the development environment.

`Directory.Packages.props`, both NuGet lock files, `package-lock.json` and `.config/dotnet-tools.json` record the build dependencies. Reproduce the checks with the following commands.

```bash
dotnet restore PrivatePlayback.sln --locked-mode
dotnet list PrivatePlayback.sln package --vulnerable --include-transitive
npm ci --ignore-scripts
npm audit
```

The release checks reported no known vulnerabilities in these package audits. Results depend on advisory data at scan time. See [third-party notices](../THIRD_PARTY_NOTICES.md).
