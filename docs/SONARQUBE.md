# SonarQube release analysis

Private Playback 2.0.0 passed the built-in Sonar way Quality Gate on a local SonarQube Community Build 26.12.0.136340 with SonarScanner for .NET 12.2.0 and Java 21. The previous-version baseline used the published 1.1.0 code. The run imported VSTest, OpenCover and JavaScript LCOV reports. No broad analysis exclusions or inline issue suppressions were introduced.

| Check | Result |
| --- | --- |
| New code coverage | 90.6% |
| Overall coverage | 95.5% |
| New and overall duplication | 0.0% |
| Active issues and hotspots | 0 |
| Bugs, vulnerabilities and code smells | 0 |

The release evidence contains the gate and measure exports. Results refer to the tested server and quality profiles. A separately managed instance with additional policies can yield different findings.

## Reproduce

Use the full Git history, locked dependencies and the pinned tool manifest. Run `npm ci --ignore-scripts` and `./scripts/verify.sh` before analysis so that `artifacts/web.lcov` exists. Follow the [SonarQube workflow](../.github/workflows/sonarqube.yml) with a reachable host and an analysis token supplied by the environment. The workflow waits for the server verdict. To reproduce the new-code comparison, analyse version 1.1.0 first with its matching SDK and set the baseline to previous version.

The remote workflow is manual. The local release run used an isolated server, independent of GitHub secrets.
