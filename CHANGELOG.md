# Changelog

All notable changes follow Semantic Versioning. Dates use ISO 8601.

## [2.0.0] - 2026-12-19

- **Breaking change**. Saving a policy permanently erases the playback fields it blocks, including prior watched marks, play counts and dates. Back up first. Schema-1 installations keep their previous cleanup scope until settings are reviewed and saved.
- Incognito additionally removes and blocks favourites, ratings, likes and per-title audio and subtitle choices. Reject current and legacy item actions and prevent adding items to playlists and collections. Retain active sessions, diagnostics and the temporary queue.
- Hide supported favourite and list actions and search suggestions in the bundled web client. Keep ordinary accounts and search results available.
- Show ten users per page. Add first and last controls, clearer descriptions in all 14 languages and a scrollable deletion review, including filtered-out accounts.
- Test retained media keys with EF Core SQLite and both modern and legacy actions on Jellyfin 12.4.

## [1.1.0] - 2026-12-19

- Search by name or account ID. Filter by policy, role, account availability and unsaved changes in all 14 languages.
- List 20 accounts per page and build editors on demand. Retain drafts across pages and include hidden accounts in progress removal confirmations.
- Align Custom labels and hints, restore checked indicators and centre the Save label. Follow the Jellyfin dashboard theme and keyboard conventions.
- Keep ordinary unconfigured users out of the stored policy list. Discard outdated view responses and require a matching per-user preview before exposing Clear.
- Request no-store for administrative responses. Existing GUID, XML schema and server-side playback policies are unchanged.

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
