# Architecture for Jellyfin 12.4

## Activation and settings

`PluginServiceRegistrator` checks ABI `12.4.0.0` and the identity and lifetime of the core singleton `IUserDataManager`. A mismatch leaves Jellyfin's service intact and disables maintenance. A later replacement also makes status inactive. The two activity consumers require a separate exact match. Their absence disables the Incognito option and reports partial support.

A validated schema-1 snapshot maps stable user IDs to immutable policies. Missing users default to Normal. The dashboard accepts named and numeric modes and normalises IDs with or without hyphens. The configuration writer serialises to a sibling file, replaces the XML and then publishes the new snapshot. A failed save keeps the previous snapshot. Invalid startup XML is retained for repair and protection is inactive.

## Playback and isolation

Normal accounts delegate both save overloads, batch reads, resume data and stream selection resets to Jellyfin. Protected accounts get detached copies of playback data. Under one of 512 locks keyed by account and item, the decorator reads the latest baseline and builds the allowed result. A blocked position becomes zero. Blocked watched state, history and Incognito track preferences come from the baseline. Playback events preserve newer ratings and favourites. Unchanged results skip persistence.

Incognito filters the core playback start and stop activity loggers for the primary user. It passes through other events and keeps the session manager intact. Admins can inspect current titles, position and client sessions.

## Resume removal

The hosted service reacts to startup and policy publication. It enumerates only IDs with progress blocked. A read-only EF Core projection retrieves distinct item IDs with nonzero progress outside retention. This includes alternate editions hidden by Continue Watching. Writes go through Jellyfin's own manager using the cached item and the current policy under the same lock as playback. Missing items and recoverable storage failures set `CleanupPending`. Other items can still be cleaned. Save again or restart to retry.

Missing accounts are skipped. Deleted items retained for a future library reattachment, unavailable servers, unrelated plugins and backups are outside the cleanup guarantee. Full history cleanup is a separate elevated, per-account action with a preview and confirmation. It enumerates non-folder video, audio and book items. Both operations can take time on large libraries.

## Web controls

An ASP.NET Core startup filter adds one same-origin deferred script to eligible HTML responses for `/web/` and `/web/index.html`, including base-path deployments. It leaves files on disk intact. Other responses, partial requests, streaming and encoded content bypass the transformation. The HTML has no user data. The authenticated `GET /PrivatePlayback/Me/Controls` returns three non-cacheable visibility flags for the signed-in user.

The script uses the existing client, discards late answers after account changes and removes its CSS when protection is absent or the check fails. It targets watched buttons on detail pages, cards, lists and multi-selection menus. Other clients can still display those actions. Persistence always follows server policy.

## Personalised sections

An MVC convention adds a scoped filter to four named Jellyfin.Api methods only. The original controller runs first. Successful results for the current authenticated viewer respect the progress, watched and history switches independently. Ordinary accounts, another user's results, error responses and other controllers pass through.

- Progress disabled returns empty current and legacy resume feeds. Jellyfin can otherwise include a partially watched series even with zero saved positions.
- Watched status protected returns an empty general Next Up feed. Queries for one series stay available for navigation. The built-in web helper hides the Next Up row on the series page.
- History protected removes only movie recommendation categories based on earlier playback. Recommendations based on likes remain available. The helper also hides recent and frequent playback rows in the classic music suggestions view.

The plugin does not overwrite home screen settings, browser history, third-party storage or the play queue. Preserved historical state can still be read through item details or filters. To remove it, use the separate explicit cleanup.
