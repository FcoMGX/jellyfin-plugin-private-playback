# Behaviour decisions

## What changed since the beta

The [beta research](https://github.com/FcoMGX/jellyfin-plugin-private-playback/blob/579a170/docs/JELLYFIN_RESEARCH.md) documented several limits. The client decides whether to render watched controls. Playback activity is independent of per-item history. External consumers maintain independent stores.

Version 1.0 adds a server-delivered web helper and optional filtering of the two dashboard playback loggers. It keeps existing modes, adds Incognito for track and activity privacy, and permanently removes previous resume positions for progress-blocked accounts. Activation warns before newly disabling progress in the dashboard. Existing policies also trigger the removal during upgrades.

## Deliberate boundaries

- Keep administrator visibility of active streams, current position, authentication and session events.
- Keep normal accounts on the core code paths. Allow seeking and live track changes. Reserve favourite and rating restrictions for Incognito.
- Erase newly blocked fields on save, with a review of every affected account. Schema 1 retains the old cleanup scope until an administrator saves schema 2. Suppress the general Next Up feed and retain per-series navigation.
- Do not delete external reporting data. Warn about recognised active integrations so administrators can configure each separately.
- Avoid editing installed web files. A missed client-side selector can result in a visible button but cannot grant a write blocked by the manager.
- Prefer visible inactive status when contracts change. Do not promise anonymity or suppress operational logs.
