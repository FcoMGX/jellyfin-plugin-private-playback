# Architecture for Jellyfin 12.4

## Activation and settings

`PluginServiceRegistrator` checks ABI `12.4.0.0` and the identity and lifetime of the core singleton `IUserDataManager`. A mismatch leaves Jellyfin's service intact and disables maintenance. A later replacement also makes status inactive. The two activity consumers require a separate exact match. Their absence disables the Incognito option and reports partial support.

A validated policy snapshot maps stable user IDs to immutable policies. Missing users default to Normal. The dashboard accepts named and numeric modes and normalises IDs with or without hyphens. The configuration writer serialises to a sibling file, replaces the XML and then publishes the new snapshot. A failed save keeps the previous snapshot. Invalid startup XML is retained for repair and protection is inactive.

## Playback and isolation

Normal accounts delegate both save overloads, batch reads, resume data and stream selection resets to Jellyfin. Protected accounts get detached copies of playback data. Under one of 512 locks keyed by account and item, the decorator reads the latest baseline and builds the allowed result. A blocked position becomes zero. Blocked watched state, history and Incognito marks and track preferences come from the current baseline. For schema 2 those categories are cleared when the policy is applied. Playback events preserve newer ratings and favourites. Unchanged results skip persistence.

Incognito filters the core playback start and stop activity loggers for the primary user. It passes through other events and keeps the session manager intact. Admins can inspect current titles, position and client sessions.

## Automatic removal

The hosted service runs on startup and synchronously on policy publication. Schema 1 retains progress-only removal until an administrator reviews and saves the expanded scope as schema 2. The dashboard compares the old and new categories and displays the account names and fields to be cleared before posting. The comparison includes users outside the visible page. A second read checks for changed settings after the review.

An EF Core query selects the account by immutable ID and checks only blocked fields. Jellyfin can retain keys for removed items under a shared placeholder until a later scan. An EF Core update clears just the protected values of retained rows for this account, preserving their keys, retention date and other data. Live rows are projected to distinct item IDs, including alternate editions. The decorator re-reads current data and policy under the same lock as playback. It saves changes through Jellyfin’s manager for cache coherence. Unavailable items and recoverable storage failures set `CleanupPending`. Other accounts can still be cleaned. Save again or restart to retry.

Missing accounts are skipped. Backups and third-party data are outside this operation. The independent manual cleanup is an elevated, per-account action with a preview and confirmation. It enumerates non-folder video, audio and book items and clears the four playback fields. Both operations can take time on large libraries. Pause playback during changes and check the resulting status.

## Web controls

An ASP.NET Core startup filter adds one same-origin deferred script to eligible HTML responses for `/web/` and `/web/index.html`, including base-path deployments. It leaves files on disk intact. Other responses, partial requests, streaming and encoded content bypass the transformation. The HTML has no user data. The authenticated `GET /PrivatePlayback/Me/Controls` returns four non-cacheable visibility flags for the signed-in user.

The script uses the existing client, discards late answers after account changes and removes its CSS when protection is absent or the check fails. It targets watched buttons on detail pages, cards, lists and multi-selection menus. The Incognito flag also hides supported favourite controls, list actions and the suggested titles on the search page. Other clients can still display those actions. Persistence always follows server policy.

## Personalised sections

An MVC convention adds a result-processing action filter to four named Jellyfin.Api feed methods. The original controller runs first. Successful results for the current authenticated viewer respect the progress, watched and history switches independently. Ordinary accounts, another user's results, error responses and other controllers pass through.

- Progress disabled returns empty current and legacy resume feeds. Jellyfin can otherwise include a partially watched series even with zero saved positions.
- Watched status protected returns an empty general Next Up feed. Queries for one series stay available for navigation. The built-in web helper hides the Next Up row on the series page.
- History protected removes only movie recommendation categories based on earlier playback. Recommendations based on likes remain available outside Incognito. The helper also hides recent and frequent playback rows in the classic music suggestions view.

A separate action filter rejects named manual actions for authenticated Incognito actors before the controller runs. This covers the current and legacy watched, favourite, rating and user-data actions, playlist creation and item editing, and collection creation and item changes. Playback reports, queue operations and reads still reach Jellyfin. Target-account data protection remains in the manager. The convention checks the core assembly, controller and action names to avoid intercepting unrelated plugins.

The plugin does not overwrite home screen settings, browser history, third-party storage or the play queue. Existing playlists and collections can have other owners or collaborators and are left intact.
