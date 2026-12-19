# Privacy and operational boundaries

| Area | Release behaviour |
| --- | --- |
| Access | Status, preview and full cleanup require Jellyfin elevation. An ordinary account receives 403 on status. The authenticated web helper derives identity from Jellyfin's claim and returns only four visibility flags. |
| Server enforcement | The effective manager filters writes for protected accounts even when a client ignores the UI or submits direct user-data updates. The visual helper is optional. |
| Validation | Invalid IDs, duplicates, unknown modes, unsupported schemas, over 2,048 policies and display names over 256 characters are rejected. Invalid XML at startup leaves normal persistence enabled with an inactive status. |
| Dashboard | User names and plugin names are inserted using textContent. The web extension checks same-origin URLs, uses the existing client and stores no credentials. |
| Persistence | The plugin has no separate playback database. The privacy index reads live candidate IDs via EF Core. Live writes use Jellyfin’s manager. EF Core updates detached retention rows within the selected account and field scope. Cleanup is per account and may require a retry after a storage error. |
| Visibility | Current sessions, operational logs, authentication, security activity and other event consumers remain available. Incognito omits only new core playback start and stop activity entries for the primary user. |
| Distribution | Version-specific guard, locked dependencies, ZIP checksums, CI, package audits and a local SonarQube analysis. |

## Residual limitations

An administrator can disable the plugin or change policies. Another plugin can write its own records or replace a service. Existing dashboard entries, shared lists, diagnostics, device caches, Trakt, Webhook, Playback Reporting, proxies and backups can contain historical data. Uninstalling the plugin restores normal playback recording. Recover deleted data from backups only.

The stale-edit check reduces conflicting dashboard edits. It does not provide transactional comparison across multiple clients. Stop playback on the selected account during migration and destructive maintenance. Check status and the pending-cleanup warning before relying on protection.

See [security policy](../SECURITY.md) for reporting and [tests](TEST_RESULTS.md) for the scope of verification.
