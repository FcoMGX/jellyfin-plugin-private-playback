# Private Playback 1.0.0 verification

Tested with .NET SDK 10.0.405, Jellyfin Server 12.4.0.0, the matching official web client, isolated temporary accounts and synthetic media. No production library was used.

| Check | Result |
| --- | --- |
| Locked restore, Debug and Release builds | Passed, zero build warnings or errors |
| .NET tests | 95 passed, including policy, concurrency, collection, cleanup, service registration and response handling |
| JavaScript tests | 22 passed, including all 14 locales, direction, account switches, stale answers, deletion confirmation and configuration failure |
| Dependency checks | NuGet including transitives and npm reported zero known vulnerabilities |
| SonarQube | Passed with 95.2% overall coverage and 93.1% on new code. See [analysis](SONARQUBE.md). |
| Server integration | Passed with five server starts, two devices for a protected account, an ordinary account and an administrator |
| Browser | Chrome with official server-hosted Jellyfin Web, movie details, account switch, configuration save and reload |
| Upgrade rehearsal | The catalog offered 1.0.0.0, the installed assembly and artwork matched, schema-1 Private history was retained and Incognito persisted after a dashboard save |

## Persistence checks

- The protected account lost the seeded resume position at activation and on valid configuration recovery. Direct requests to set progress and change watched state, concurrent manual actions and both unwatch routes preserved the protected values. The test read them again after removing the plugin and restarting.
- Direct MP4, remux and downscaled transcode outputs decoded. Two simultaneous private sessions kept saved progress at zero. The administrator's live sessions endpoint showed the active title and a positive position.
- Incognito omitted playback start and stop activity. Normal playback activity and authentication events remained. Episode completion, Next Up, Continue Watching and season and series counts followed the active policy.
- Prior episodes were seeded before privacy activation. The protected account received empty general Next Up and resume feeds, including the legacy resume route. Per-series navigation still returned the next episode. Both general feeds remained populated for the normal account.
- The normal account retained pre-existing data through policy activation, saved progress, marked and unmarked items, advanced Next Up and retained ratings, favourites, history and progress after another user's cleanup and a restart.
- The dashboard preview and explicit full cleanup were idempotent and preserved favourites and ratings. Invalid XML reported inactive enforcement. Restoring settings restarted protection.
- In the same browser, the protected movie detail page hid the watched action and had no Resume button before and after reload. The normal account showed both actions for the same movie. The protected home page hid Next Up, Continue Watching, Listening and Reading. The normal home page showed seeded Next Up and Continue Watching rows. Favourites remained available to both.

## Scope

The automated web tests use jsdom. Live Chrome checks covered the named pages and flows. Native, remote-hosted and third-party clients were not exhaustively tested. Translations were checked for completeness and rendering logic without independent native-language review. The suite does not establish a performance guarantee for a production library or privacy in external reporting systems.

See the [integration script](../scripts/integration-test.sh), [CI workflow](../.github/workflows/ci.yml) and [manual test plan](MANUAL_TEST_PLAN.md).
