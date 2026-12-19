# Packaging and distribution

Run `scripts/build.sh` and `scripts/package.sh` from a clean Git checkout. Package timestamps default to `SOURCE_DATE_EPOCH=1797638400`, entries are sorted and `zip -X` removes extra metadata. The source archive includes tracked files. The .NET SDK incorporates the source revision, so byte comparisons should use matching commits, SDKs and tools.

The installable `private-playback_1.0.0.0.zip` contains `Jellyfin.Plugin.PrivatePlayback.dll`, `meta.json` and `private-playback.png` at its root. The source and verification archives are separate. Use `sha256sum -c SHA256SUMS` with all three downloaded archives.

## Publication order

1. Confirm locked restore, analyzers, test suites, real-server integration and SonarQube. Use the CI artifacts from the exact release commit.
2. Tag that revision and publish the install and source ZIPs, verification evidence and SHA-256 checksums. Verify the downloaded bytes.
3. Prepend the entry to the [public repository manifest](https://raw.githubusercontent.com/FcoMGX/jellyfin-plugin-private-playback/main/manifest.json) with GUID `bb23ffd1-026a-4598-8133-e77ae50ccad7`, ABI `12.4.0.0`, immutable download URL and the checksum expected by Jellyfin. Keep the beta for older servers. The catalog image references the tagged file.
4. Refresh the catalog on an isolated Jellyfin server. Install from the public URL and compare the assembly and image to the release. Restart and confirm that the old XML maps to the correct policies.

The release tag precedes the catalog commit. Use the manifest from `main` to receive future updates. See the [installation guide](../README.md) for beta migration.
