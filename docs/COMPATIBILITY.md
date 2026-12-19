# Compatibility

| Plugin | Server ABI | Runtime | Status |
| --- | --- | --- | --- |
| 2.0.0.0 | 12.4.0.0 | .NET 10 | Current |
| 1.1.0.0 | 12.4.0.0 | .NET 10 | Previous release |
| 1.0.0.0 | 12.4.0.0 | .NET 10 | Previous release |
| 0.9.0.0 | 10.11.11.0 | .NET 9 | Legacy beta |

The [Jellyfin catalog](https://raw.githubusercontent.com/FcoMGX/jellyfin-plugin-private-playback/main/manifest.json) retains the legacy package for older servers. Jellyfin's catalog compatibility rules can offer a package on a later server. Active enforcement requires the exact tested ABI. Always check the status page.

The GUID is unchanged. The configuration dashboard reads schema 1 and saves schema 2 after review. Mode 0 stays Normal, 1 stays Private history and 2 stays Custom. Mode 3 selects Incognito. **Back up before upgrading.** Existing positions are permanently removed on startup for users with progress disabled. The expanded wipe requires a settings save for schema-1 accounts. The beta's `autoUpdate` flag was false. Use the catalog to select the upgrade if needed.

Jellyfin Web 12.4 served by the same server supports the optional visual changes. Native apps and separately hosted web clients retain their own UI. Cached pages, a strict content security policy, proxies and different markup can limit button hiding. Refresh after an update. All clients using Jellyfin's core user-data manager share server-side enforcement.
