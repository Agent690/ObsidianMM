# Current status — 2026-12-27

**Stable release: HOLD.** Evidence is grouped by the exact build and test environment, not by the newest version number.

| Evidence | Build / run | Result |
|---|---|---|
| Public download | [Pre-alpha build 1](https://github.com/Agent690/ObsidianMM/releases/tag/v0.1.0-prealpha-build.1), `041de74` | Unsigned; older than current main |
| Installed on owner PC | `0.1.0-alpha.1+e5ded8d62cfc` (build 20) | 263 installed manifest hashes, self-check and both performance runs passed; owner retained this build |
| Verified main at review | `ca4757dc944d3566b25f49e8a1ba3b3afb1f4ff1`, [CI run 51980139299](https://github.com/Agent690/ObsidianMM/actions/runs/51980139299) | All three hosted CI jobs passed |
| CI candidate for `ca4757d` | [Release-candidate artifact](https://github.com/Agent690/ObsidianMM/actions/runs/51980139299/artifacts/17925310697) | ZIP, EXE, MSI, SBOM and automated installer tests; no publication or owner-PC installation established by this run |
| Wukong real-game record | Steam build `21393610`, owner's older installed build | Owner previously confirmed five mods working; 25 December read-only Check files verified 863 files; independent game/save/framework hashes for 883 files unchanged |
| Physical DPI / performance | Earlier owner-PC fixture builds, [BUG-053](TEST_MATRIX.md#bug-053-my-mods-plan-cancel-clipped-at-short-window-height), [BUG-054](TEST_MATRIX.md#bug-054-maximum-ui-scale-exceeds-per-monitor-work-area) | All five measurement targets and five display scales at app Size 115% passed; maximum 200%/150% post-fix fixture passed |

The packaging job passed its throwaway-certificate self-test. Required production signing configuration and signed-manifest verification were skipped. The [25 December candidate](RELEASE_CHECKLIST.md#previous-candidate-checks-25-december) retains its own evidence, including the earlier BUG-050 local run of 1,706 tests and 259 captures.

## Merged vNext changes

| Phase | Merged change | Main commit | Hosted CI |
|---|---|---|---|
| A00 | [Screenshot harness on constrained displays](https://github.com/Agent690/ObsidianMM/pull/212) | `65e1a64` | [Passed](https://github.com/Agent690/ObsidianMM/actions/runs/51949095464) |
| A01 | [Archive classification query](https://github.com/Agent690/ObsidianMM/pull/213) | `4e06b0d` | [Passed](https://github.com/Agent690/ObsidianMM/actions/runs/51953171440) |
| A02a | [Bundled adapter registry](https://github.com/Agent690/ObsidianMM/pull/214) | `6d11069` | [Passed](https://github.com/Agent690/ObsidianMM/actions/runs/51958656302) |
| A03a | [Build-specific compatibility evidence](https://github.com/Agent690/ObsidianMM/pull/215) | `ca4757d` | [Passed](https://github.com/Agent690/ObsidianMM/actions/runs/51980139299) |

The [test matrix](TEST_MATRIX.md) separates local fixture counts from hosted results. These merges establish the source baseline through A03a. They do not qualify a new game or authorize a release.

## Remaining work

- S07: production signing is not configured/verified for the stable candidate.
- S09: reference-PC measurements and physical display tests exist; confirm exact final-candidate acceptance and record missing reference hardware details.
- S10: full new-candidate real-game smoke checklist and clean consumer Windows installation/upgrade on a spare profile/VM still pending. Preserve the owner's existing compatibility records and backups. Do not run destructive installer-test scripts on the production profile.
- S11: independent final review and sign-off.
- Nexus: owner decision on registered public integration or explicitly testing-only personal-key use.
- Owner approval, release version/changelog review and publication. No agent merges or publishes.

See the [release checklist](RELEASE_CHECKLIST.md), [bug tracker](BUG_TRACKER.md), [test matrix](TEST_MATRIX.md), [handover](HANDOVER.md), [decision log](DECISIONS.md) and [GitHub workflow](../development/GITHUB_WORKFLOW.md). Historical records remain unchanged in meaning; date and build identity determine which result applies.
