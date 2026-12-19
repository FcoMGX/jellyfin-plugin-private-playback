# Contributing

Changes must remain narrowly focused on per-user playback privacy and must leave Jellyfin binaries and installed web files unchanged. Start from the exact Jellyfin 12.4.0 source baseline documented in `docs/JELLYFIN_RESEARCH.md`.

Before proposing a change:

1. explain the exact core call path and public plugin contract involved;
2. add a result-oriented test, including an API/runtime case for persistence changes;
3. run `npm ci --ignore-scripts`, locked restore, Release build, unit tests, `scripts/verify.sh` and packaging;
4. run `scripts/integration-test.sh` against a fresh Jellyfin 12.4.0 portable installation;
5. update documentation and `CHANGELOG.md` without claiming unexecuted results.

Do not add a runtime dependency when .NET or Jellyfin already supplies the required capability. Never commit real credentials, server data, media libraries or integration-test roots. Do not use `NOSONAR` or broad analysis exclusions.

Code follows the repository `.editorconfig`, Jellyfin ruleset, nullable annotations, warnings-as-errors policy and GPL-3.0-only licence.
