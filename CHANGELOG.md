# Changelog

All notable changes follow Semantic Versioning. Dates use ISO 8601.

## [1.0.0] - 2026-12-19

- Target Jellyfin Server 12.4 and .NET 10. Keep the plugin GUID and existing policies.
- **Breaking change** — Startup and settings saves permanently clear resume positions on library items for all accounts with progress disabled, including existing private policies. Back up first.
- Suppress protected resume and general Next Up feeds, recent music rows and movie suggestions derived from playback. Keep per-series navigation and favourite recommendations.
- Hide supported watched and unwatched actions in the built-in Jellyfin Web for protected accounts.
- Include catalog art and German, Hindi, Arabic, Bengali and Urdu translations, with right-to-left layout for Arabic and Urdu.
- Add opt-in Incognito to freeze track choices and omit new primary-user playback start/stop entries from dashboard activity.
- Protect batch and alternate-version reads and avoid stale favourite and rating updates during playback.
- Refresh the cached library item on cleanup. Require preview in the dashboard before confirmation.
- Publish settings after successful replacement of the XML file. Report invalid configuration and late service replacement.
- Recognise string and numeric modes, normalise user IDs, detect conflicting edits and warn about selected reporting plugins.
- Enable automatic updates for the new package. Beta installations can select the upgrade from the catalog.

## [0.9.0] - 2026-08-10

Initial beta targeting Jellyfin Server 10.11.11 only.

- Added per-user normal, fully private and custom policies.
- Added pre-transaction server-side protection for resume position, watched state, play count and last-played date.
- Added enforcement for playback and direct/manual UserData API paths.
- Added explicit previewed, confirmed and idempotent cleanup of existing playback data.
- Added dashboard configuration and nine localisations with `en-GB` fallback.
- Added exact-version/descriptor activation guard and normal-behaviour fail-safe.
- Added unit, concurrency, performance and real Jellyfin integration tests.
- Added deterministic install/source packaging, checksums and CI workflows.
