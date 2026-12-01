# Release checklist (after stabilization)

Tick an item only with evidence: a run id, a PR or a file. It complements [RELEASE.md](../RELEASE.md) (process) and [RELEASE_AUDIT.md](../RELEASE_AUDIT.md) (Phase 19 gate audit).

## Stabilization phases

- [x] **S00** baseline audit: this folder (awaiting owner approval)
- [x] **S01** deployment safety: RISK-001 and RISK-002 fixed, hard links not reproducible (PR #46, runs 46654832425 before / 46656058378 after; awaiting owner approval)
- [x] **S02** crash recovery: BUG-001 to BUG-005 fixed, with tests (PR #47, runs 46659930061 before / 46661188296 after; awaiting owner approval)
- [x] **S03** archive security: RISK-003 closed (not reproducible as written; limit gap fixed); crafted-archive corpus in CI (PR #48, runs 46681351490 before / 46682926920 after; awaiting owner approval)
- [ ] **S04** Nexus reliability: RISK-005 and RISK-006 fixed (PR #49, runs 46688008436 before / 46689520759 after; awaiting owner approval); sign-in design note written. **Registration path still to be decided by the owner** (MISS-002)
- [x] **S05** database reliability: RISK-004 fixed (PR #50, runs 46698152089 before / 46699516285 after; awaiting owner approval)
- [x] **S06** mod lifecycle: partial runs explicit and tested (BUG-006, runs 46706696659 before / 46708136949 after); MAINT-001 done, screenshots unchanged (run 46718337261) (PR #51 merged at an intermediate commit; PR #52 completed it, merged; `main` run 46725413960 green)
- [ ] **S07** distribution: setup, zip and MSI from one build, placeholder icon, signing path, packaging tests (PR #41, run 46641886712). **Repairs:** pinned Inno Setup 6.7.4 (RISK-008) and stale-file removal on upgrade (RISK-007), PR #53, runs 46725982746 before / 46727776356 after; awaiting owner approval. Still open: the final installer icon (after S08)
- [ ] **S08** OG logo and eighth theme, with artwork rights confirmed
- [ ] **S09** performance: search target measured on CI (57 ms with 10,000 mods, run 46746668270); BUG-007 fixed; MAINT-002 done (PR #54; awaiting owner approval). **Still open:** `--measure` on the owner's reference PC
- [ ] **S10** real-world: Wukong smoke test passed on the owner's PC; Windows 10 and 11 install checks
- [ ] **S11** independent audit signed off

## Every release candidate (automated in CI; record the run id)

- [ ] Build has 0 warnings; format passes; all tests pass
- [ ] `--self-check` exit code 0
- [ ] gitleaks reports no leaks; no High or Critical vulnerable packages
- [ ] SBOM and licence allow-list pass
- [ ] Zip clean-install test: all PASS
- [ ] Setup test (install, repair, upgrade, conflicts, uninstall, data kept): all PASS
- [ ] MSI test (install, repair, upgrade, conflicts, uninstall, data kept): all PASS
- [ ] Signing self-test: PASS; `release-manifest.json` lists every artifact with its signature state
- [ ] Final folder assembled (`assemble-release.ps1` PASS: exactly 8 files, packages byte-identical to the tested ones)
- [ ] SHA-256 for zip, setup, MSI and SBOM recorded in the release notes

## Owner gates

- [ ] No open Critical or High item in BUG_TRACKER.md
- [ ] Nexus Mods: app registered, **or** Nexus features released as personal-key / testing only, and stated in the release notes
- [ ] Signing decided: signed, **or** unsigned with visible notice (current policy)
- [ ] Version set in `Directory.Build.props`; CHANGELOG "Unreleased" moved under it
- [ ] Owner approval recorded in the release PR
- [ ] The GitHub release is created by the owner (draft first). The assistant never publishes.
