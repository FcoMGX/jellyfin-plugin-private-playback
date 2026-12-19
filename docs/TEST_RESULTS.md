# Private Playback 2.0.0 verification

Tested with .NET SDK 10.0.405, Jellyfin Server 12.4.0.0, the matching official web client, isolated temporary accounts and synthetic media. No production library was used.

| Check | Result |
| --- | --- |
| Locked restore, Debug and Release builds | Passed, zero build warnings or errors |
| .NET tests | 120 passed, including policy, concurrency, collection, cleanup, service registration and response handling |
| JavaScript tests | 34 passed, including 14 locales, direction, directory filters, 2,500 synthetic users, hidden edits, account switches, delayed responses, deletion confirmation and configuration failure |
| Dependency checks | NuGet including transitives and npm reported zero known vulnerabilities. All 29 npm packages had verified registry signatures |
| SonarQube | Passed with 95.3% overall coverage and 89.2% on new code. See [analysis](SONARQUBE.md). |
| Server integration | Passed with five server starts, two devices for a protected account, an ordinary account and an administrator |
| Browser | Chrome with official server-hosted Jellyfin Web, movie details, account switch, configuration save and reload |
| Upgrade rehearsal | Upgrade from 1.1.0.0 targets the same ABI and retains the schema-1 configuration. See the [catalog verification procedure](PACKAGING.md) |

## Configuration checks

- Chrome loaded the bundled administrator page. The directory exercise supplied 2,500 synthetic entries in the user list response. It searched for an accented name, operated a disclosure and checkbox with the keyboard, checked first, previous, next and last pages, filtered pending edits and checked a 160-character name. Only 10 rows are mounted at a time.
- The 14 locale layouts were checked at 1,370 and 320 CSS pixels, with alternating light and dark themes. Checks include the Save label centre, the alignment of all three labels and hints, checked and unchecked icons, and horizontal overflow. A separate 320-pixel review exercised 300 accounts, keyboard scrolling and Escape. The release evidence contains the scoped axe-core results.
- A separate run used the actual server user list. It previewed and cancelled a cleanup, saved a custom policy while that account was filtered out, reloaded and verified that the other account retained Incognito.
- The administrative controller requires Jellyfin elevation. Both controllers disallow storage of user-specific responses in caches. Automated tests cover conflicting administrator edits, invalid or mismatched preview responses and destructive confirmation.

## Persistence checks

- The protected account lost the seeded resume position at activation and on valid configuration recovery. Private history erased watched marks, counts and dates and allowed favourites and ratings. Incognito erased those marks too. Current and legacy favourite, rating, watched and item-data actions returned 403, including concurrent manual writes. Playlist and collection creation were also refused. The test read them again after removing the plugin and restarting.
- Five SQLite scenarios exercised detached keys, independent custom fields, duplicate live candidates, repeated cleanup and account isolation. The tests use the Jellyfin entity model with synthetic records.
- Direct MP4, remux and downscaled transcode outputs decoded. Two simultaneous private sessions kept saved progress at zero. The administrator's live sessions endpoint showed the active title and a positive position.
- Incognito omitted playback start and stop activity. Normal playback activity and authentication events remained. Episode completion, Next Up, Continue Watching and season and series counts followed the active policy.
- Prior episodes were seeded before privacy activation. The protected account received empty general Next Up and resume feeds, including the legacy resume route. Per-series navigation still returned the next episode. Both general feeds remained populated for the normal account.
- The normal account retained pre-existing data through policy activation, saved progress, marked and unmarked items, advanced Next Up and retained ratings, favourites, history and progress after another user's cleanup and a restart.
- The dashboard preview and explicit full cleanup were idempotent and preserved favourites and ratings. Invalid XML reported inactive enforcement. Restoring settings restarted protection.
- In the same browser, the protected movie detail page hid the watched action and had no Resume button before and after reload. The normal account showed both actions for the same movie. The protected home page hid Next Up, Continue Watching, Listening and Reading. The normal home page showed seeded Next Up and Continue Watching rows. Favourite controls and search suggestions were hidden only for Incognito. Both accounts could search and start a fresh query.

## Scope

The automated web tests use jsdom. Live Chrome checks covered the named pages and flows. Native, remote-hosted and third-party clients were not exhaustively tested. Translations were checked for completeness and rendering logic without independent native-language review. The suite does not establish a performance guarantee for a production library or privacy in external reporting systems.

See the [integration script](../scripts/integration-test.sh), [CI workflow](../.github/workflows/ci.yml) and [manual test plan](MANUAL_TEST_PLAN.md).
