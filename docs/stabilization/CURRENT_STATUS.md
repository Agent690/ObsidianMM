# Current status — 2026-12-25

**Stable release: HOLD.** Evidence is grouped by the exact build and test environment, not by the newest version number.

| Evidence | Build / run | Result |
|---|---|---|
| Public download | [Pre-alpha build 1](https://github.com/Agent690/ObsidianMM/releases/tag/v0.1.0-prealpha-build.1), `041de74` | Unsigned; older than current main |
| Installed on owner PC | `0.1.0-alpha.1+e5ded8d62cfc` (build 20) | 263 installed manifest hashes, self-check and both performance runs passed; owner retained this build |
| Latest verified main | `ca7052e8da930ff0499d93b9083f0ba823583bab`, [CI run 51760301059](https://github.com/Agent690/ObsidianMM/actions/runs/51760301059) | All three hosted CI jobs passed |
| Latest main candidate | [Unsigned release-candidate artifact](https://github.com/Agent690/ObsidianMM/actions/runs/51760301059/artifacts/17838662066) | ZIP, EXE, MSI, SBOM and automated installer tests; not published or installed on owner PC |
| Wukong real-game record | Steam build `21393610`, owner's older installed build | Owner previously confirmed five mods working; 25 December read-only Check files verified 863 files; independent game/save/framework hashes for 883 files unchanged |
| Physical DPI / performance | Earlier owner-PC fixture builds, [BUG-053](TEST_MATRIX.md#bug-053-my-mods-plan-cancel-clipped-at-short-window-height), [BUG-054](TEST_MATRIX.md#bug-054-maximum-ui-scale-exceeds-per-monitor-work-area) | All five measurement targets and five display scales at app Size 115% passed; maximum 200%/150% post-fix fixture passed |

Latest main CI passed build, formatting, unit/integration tests, self-check, screenshot harness, developer-tool and documentation-link checks, security and dependency scans, SBOM/licence checks and ZIP/EXE/MSI qualification. The production-signing steps were skipped for the unsigned CI candidate. The local BUG-050 fixture regression passed 1,706 tests and 259 captures; the count is local evidence, not a claimed count from a later CI log.

## Remaining work

- S07: production signing is not configured/verified for the stable candidate.
- S09: reference-PC measurements and physical display tests exist; confirm exact final-candidate acceptance and record missing reference hardware details.
- S10: full new-candidate real-game smoke checklist and clean consumer Windows installation/upgrade on a spare profile/VM still pending. Preserve the owner's existing compatibility records and backups. Do not run destructive installer-test scripts on the production profile.
- S11: independent final review and sign-off.
- Nexus: owner decision on registered public integration or explicitly testing-only personal-key use.
- Owner approval, release version/changelog review and publication. No agent merges or publishes.

See the [release checklist](RELEASE_CHECKLIST.md), [bug tracker](BUG_TRACKER.md), [test matrix](TEST_MATRIX.md), [handover](HANDOVER.md), [decision log](DECISIONS.md) and [GitHub workflow](../development/GITHUB_WORKFLOW.md). Historical records remain unchanged in meaning; date and build identity determine which result applies.
