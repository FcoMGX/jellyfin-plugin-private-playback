# Private Playback for Jellyfin

Choose what Jellyfin remembers for each account. **2.0.0** targets Jellyfin Server **12.4** (ABI `12.4.0.0`, .NET 10). Independent, unofficial plugin. [Guía en español](docs/README.es-ES.md) · [Release](https://github.com/FcoMGX/jellyfin-plugin-private-playback/releases/tag/v2.0.0)

![Private Playback](packaging/private-playback.png)

**Back up before changing policies.** Saving a policy permanently deletes each category it blocks, including existing history. On upgrade from 1.x, the previous resume cleanup still runs. Review every account and save once to authorise the expanded cleanup. Until then, previous watched marks, history and preferences can remain visible. Check the pending-cleanup warning after saving.

## Find and edit users

Open **Dashboard → Plugins → Private Playback**. Search by name or ID, then combine the policy and account filters. Select a row to open its settings. The list shows 10 users per page with first, previous, next and last controls. Searches and page changes keep unsaved edits. Clear filters and select **Unsaved changes** to review them together. **Save** applies all drafts, including hidden rows. Leaving or reloading the page discards unsaved drafts. Cleanup under **Existing playback data** is a separate, immediate action.

Names support case-insensitive matching and common Latin accents. ID matches require at least eight hexadecimal characters. Searching runs locally over Jellyfin's user list. The server still accepts up to 2,048 saved policies. New users who retain the default Normal mode need no entry.

## Choose a policy

| Policy | Progress, watched state, counts and dates | Favourites, ratings, likes and track choices | Dashboard playback activity |
| --- | --- | --- | --- |
| Normal | Jellyfin defaults | Jellyfin defaults | Jellyfin defaults |
| Private history | Erase and block | Allowed | Jellyfin defaults |
| Incognito | Erase and block | Erase and block per title | Skip start and stop for the primary user |
| Custom | Erase and block unchecked groups | Allowed | Jellyfin defaults |

Choose **Incognito** for a guest account. You can seek, change audio or subtitles during playback, browse existing lists and queue media. Saving to playlists or collections is blocked. Existing lists and shared collections remain intact. Returning to a protected title starts at the beginning.

**Privacy limits** — An administrator can still see live sessions. Server diagnostics, clients, reverse proxies, streaming logs and other plugins can contain titles or identifiers. Authentication, security and session events stay intact. The dashboard warns about selected active reporting plugins by name. Review their settings separately. The warning list cannot certify that the account is anonymous.

The plugin hides supported watched and unwatched actions in the official Jellyfin Web served by this server. It extends the web index in memory and leaves the installed client files intact. Reload once after installation. Native applications, separately hosted clients, strict content policies or a cached index can still show those actions. Server-side protection applies independently.

In Incognito and Private history, the general Next Up and resume feeds are empty. The bundled web helper hides those rows, Continue Listening, Continue Reading and the classic music suggestions for recent and frequent plays. Movie recommendations based on prior playback are filtered. Browsing and per-series navigation remain available. Incognito also hides supported favourite controls, list actions and search suggestions.

**Search** remains usable. In Jellyfin Web 12.4, [suggestions](https://github.com/jellyfin/jellyfin-web/blob/v12.4/src/apps/legacy/features/search/api/useSearchSuggestions.ts) come from favourite, liked and random titles. We found no stored search history in the standard server or web search flow. A query can still appear in the current page URL, browser history, client caches or technical logs. The plugin does not erase those stores.

The dashboard supports English, Spanish, Portuguese, French, Italian, Traditional Chinese, Japanese, Russian, Korean, German, Hindi, Arabic, Bengali and Urdu. It follows the web interface language, with right-to-left layout for Arabic and Urdu and an English fallback.

## Install or upgrade

1. Back up Jellyfin data and the plugin configuration. Check that the server runs **12.4**.
2. In **Dashboard → Plugins → Repositories**, add **Private Playback** with the following URL if it is not already registered.

   ```text
   https://raw.githubusercontent.com/FcoMGX/jellyfin-plugin-private-playback/main/manifest.json
   ```

3. Open **Plugins → Catalog → Private Playback**, select **2.0.0.0**, install and restart Jellyfin.
4. Open **Plugins → Private Playback**. Check **Protection is active** and server version **12.4.0.0**. Select the desired policy, save, then reopen the page to confirm.

**Upgrading from 0.9.0** — The beta bundled `autoUpdate: false`. Use the catalog once after upgrading Jellyfin. The old assembly cannot run on 12.4. Avoid private playback until the new version is installed and active. Keep the existing XML. Previous private settings map to **Private history**, so choose **Incognito** explicitly for the extra protections. The new package enables future automatic updates.

For a manual installation, verify the release checksums, stop Jellyfin and extract `private-playback_2.0.0.0.zip` directly into `plugins/Private Playback_2.0.0.0/`. Move earlier binary folders outside the plugins directory. Keep `plugins/configurations/Jellyfin.Plugin.PrivatePlayback.xml`. Restart and verify the status. The source and verification archives are for developers.

## Manage data

- **Custom** controls resume position, played state and history (play count and last-played date together). Each unchecked group is deleted on save. Cleanup runs again at startup. If the dashboard reports unfinished cleanup, resolve library or storage errors and save again.
- **Existing playback data** expands a per-user preview. Review the count and account name before confirming deletion. This permanently clears those four fields for supported library items, including alternate versions. Favourites, ratings, tracks, activity entries and external stores are retained. Stop playback on the account first.
- Renaming an account keeps its policy. Select Normal on a stale account and save to remove the entry. If a second administrator saved changes, reopen the page before editing again.
- **Inactive protection** means ordinary Jellyfin persistence can occur. Check the exact server version, plugin conflicts and the XML backup. If the screen reports partial support, playback activity may still be recorded. Never rely on the plugin before checking its status after a server upgrade.
- To uninstall, remove the plugin in the dashboard and restart. Deleted data requires a backup for recovery.

## Build and test

Use the pinned .NET SDK, Node 24, npm, Bash, GNU coreutils, zip, jq and ripgrep. The integration suite also needs the official portable Jellyfin 12.4 bundle, FFmpeg and ffprobe.

```bash
npm ci --ignore-scripts
./scripts/verify.sh
./scripts/build.sh
./scripts/package.sh
JELLYFIN_BIN_DIR=/path/to/jellyfin \
PRIVATE_PLAYBACK_PLUGIN_ZIP="$PWD/artifacts/private-playback_2.0.0.0.zip" \
./scripts/integration-test.sh
```

The test server uses a fresh directory, loopback port 18396, synthetic media and test accounts. The plugin adds no runtime downloads or third-party DLLs.

[Architecture](docs/ARCHITECTURE.md) · [Source research](docs/JELLYFIN_RESEARCH.md) · [Compatibility](docs/COMPATIBILITY.md) · [Test results](docs/TEST_RESULTS.md) · [SonarQube](docs/SONARQUBE.md) · [Packaging](docs/PACKAGING.md) · [GPL-3.0-only](LICENSE)
