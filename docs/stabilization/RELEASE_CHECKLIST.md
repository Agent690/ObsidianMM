# Release readiness checklist

**Stable release: HOLD as of 2026-12-27.** Production signing (S07), final-candidate reference-PC acceptance (S09), real-world testing (S10), and independent sign-off (S11) remain open. The public download is [pre-alpha build 1](https://github.com/Agent690/ObsidianMM/releases/tag/v0.1.0-prealpha-build.1). Build 20 is an earlier unsigned testing draft. See [current status](CURRENT_STATUS.md) for distinct evidence and outstanding gates.

Record a run ID, pull request, or evidence file before checking an item. The [release policy](../RELEASE.md) describes packaging and publication. The [Phase 19 release audit](../history/RELEASE_AUDIT.md) records the earlier review.

## Stabilization phases

- [x] **S00** baseline audit: merged in #40
- [x] **S01** deployment safety: RISK-001 and RISK-002 fixed, hard links not reproducible (PR #46, runs 46654832425 before / 46656058378 after)
- [x] **S02** crash recovery: BUG-001 to BUG-005 fixed, with tests (PR #47, runs 46659930061 before / 46661188296 after)
- [x] **S03** archive security: RISK-003 closed (not reproducible as written; limit gap fixed); crafted-archive corpus in CI (PR #48, runs 46681351490 before / 46682926920 after)
- [x] **S04** Nexus reliability: RISK-005 and RISK-006 fixed (PR #49, runs 46688008436 before / 46689520759 after); sign-in design note written. **Registration path still to be decided by the owner** (MISS-002)
- [x] **S05** database reliability: RISK-004 fixed (PR #50, runs 46698152089 before / 46699516285 after)
- [x] **S06** mod lifecycle: partial runs explicit and tested (BUG-006, runs 46706696659 before / 46708136949 after); MAINT-001 done, screenshots unchanged (run 46718337261) (PR #51 merged at an intermediate commit; PR #52 completed it, merged; `main` run 46725413960 green)
- [ ] **S07** distribution: setup, ZIP and MSI from one build. Inno Setup is pinned and the upgrade cleanup passed tests (PR #53, run 46727776356). The final shared icon was verified in both installers (PR #100, run 47140244795). **Still open:** production signing. The [signed-only draft workflow](https://github.com/Agent690/ObsidianMM/actions/runs/47148324937) stopped at the required signing configuration check.
- [x] **S08** branding: the original cyan shard and eighth theme, Obsidian Pro, were merged by the owner in PR #100 at `8ae79c3`. Windows contrast, screenshots and installer checks passed (run 47140244795).
- [ ] **S09** performance: search target measured on CI (57 ms with 10,000 mods, run 46746668270); BUG-007 fixed; MAINT-002 done (PR #55, merged as 87b027e). `--measure` on the owner's reference PC done on build 19 (2026-12-19): all targets met in two runs, see [TEST_MATRIX.md](TEST_MATRIX.md#owners-reference-pc-build-19-2026-12-19). Physical U13 sweep and maximum-scale retest passed on 25 December, see [BUG-054](TEST_MATRIX.md#bug-054-maximum-ui-scale-exceeds-per-monitor-work-area). Earlier performance tests met all five targets and [main CI 51751877865](https://github.com/Agent690/ObsidianMM/actions/runs/51751877865) passed. **Still open:** confirm acceptance of the precise final candidate and complete reference-PC evidence (RAM not independently recorded).
- [ ] **S10** real-world: the owner reported a working mod in Wukong on Steam build `21393610` on 2026-12-10, and on 2026-12-19 confirmed all five enabled mods worked in game. The reports show mod operations, verified save backups, and game process detection. See the [test matrix](TEST_MATRIX.md#s10-wukong-gameplay-and-consumer-windows). The full smoke checklist and consumer Windows clean-install and upgrade tests remain open.
- [ ] **S11** record independent sign-off for the final candidate, including Windows verification of the CQA-01 repairs.

## Candidate checks at ca4757d

[CI 51980139299](https://github.com/Agent690/ObsidianMM/actions/runs/51980139299) passed the Windows, developer tools and release candidate jobs. The signing self-test used a temporary certificate. Production signing configuration and signed-manifest checks were skipped. Keep S07 open. See [build identities and merged changes](CURRENT_STATUS.md) before applying evidence to a candidate.

## Previous candidate checks (25 December)

[CI run 51760301059](https://github.com/Agent690/ObsidianMM/actions/runs/51760301059) for merged main `ca7052e`: all three jobs passed; locked restore, formatting, Release build, tests, startup self-check, screenshot harness, developer script/doc checks, gitleaks, dependency scan, SBOM/licences, ZIP/Setup/MSI install and recovery tests, and signing self-test passed. Production signing verification was skipped for the unsigned CI candidate, not passed. The [candidate artifact](https://github.com/Agent690/ObsidianMM/actions/runs/51760301059/artifacts/17838662066) is not a public release. These are hosted CI results; the exact candidate has not been installed or smoke-tested on the owner PC.

## Every release candidate (automated in CI; historical build 20 evidence)

- [x] Build has 0 warnings; format passes; all tests pass. Build 20 (`e5ded8d`): CI run 50485284923, "0 Warning(s)", `dotnet format --verify-no-changes` passed, 1018/265/402 passed, 0 failed.
- [x] `--self-check` exit code 0. Build 20: CI run 50485284923 ("Self-check exit code: 0"), and from the unpacked, setup and MSI installs in run 50486052349.
- [x] gitleaks reports no leaks; no High or Critical vulnerable packages. Build 20, run 50486052349: "no leaks found" (gitleaks 8.30.1, pinned hash); "Vulnerability scan: no known vulnerable packages."
- [x] SBOM and licence allow-list pass. Build 20, run 50486052349: every package maps to an allowed licence (SQLite 3.53.4 as reviewed "blessing"); `ObsidianMM.sbom.cdx.json` SHA-256 `c83718f1…f0e579`.
- [x] Zip clean-install test: all PASS. Build 20, run 50486052349: 12 PASS lines, none failed.
- [x] Setup test (install, repair, upgrade, conflicts, uninstall, data kept): all PASS. Build 20, run 50486052349: 20 PASS lines, none failed.
- [x] MSI test (install, repair, upgrade, conflicts, uninstall, data kept): all PASS. Build 20, run 50486052349: 14 PASS lines, none failed.
- [x] Signing self-test: PASS; `release-manifest.json` lists every artifact with its signature state. Build 20, run 50486052349: 4 PASS lines; manifest lists setup and MSI as unsigned, zip and SBOM as n/a.
- [x] Final folder assembled (`assemble-release.ps1` PASS: exactly 8 files, packages byte-identical to the tested ones). Build 20, run 50486052349.
- [x] SHA-256 for zip, setup, MSI and SBOM recorded in the release notes. Build 20 draft `v0.1.0-alpha.1-build.20` lists all four.

## Owner gates

- [ ] No open Critical or High item in BUG_TRACKER.md. Checked by Claude on 2026-12-19: the High items BUG-007, BUG-025 and BUG-026 are fixed (BUG-007 in PR #55; BUG-025 and BUG-026 in 08043fa, `SaveBackupTests`); none is open. For the owner to confirm.
- [ ] Nexus Mods: app registered, **or** Nexus features released as personal-key / testing only, and stated in the release notes
- [ ] Production signatures verified for the stable candidate. The owner chose to keep the current unsigned draft private.
- [x] Version set in `Directory.Build.props`; CHANGELOG "Unreleased" moved under it. `0.1.0-alpha.1` merged in PR #199 (owner chose this version on 2026-12-17); build 20 reports "ObsidianMM 0.1.0-alpha.1+e5ded8d62cfc". The BUG-048, BUG-049 and BUG-051 entries were moved under it on 2026-12-19.
- [ ] Owner approval recorded in the release PR
- [ ] The GitHub release is created by the owner (draft first). The assistant never publishes.
