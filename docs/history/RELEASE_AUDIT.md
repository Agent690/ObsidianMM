# Release audit (Phase 19)

> **History, superseded** by the [release checklist](../stabilization/RELEASE_CHECKLIST.md). Moved here from `docs/` on 2026-12-02; only relative links were adjusted.

Audited on 2026-12-01 against `main` at 7fb94ff plus the Phase 19 branch. Sources: [PROGRESS.md](PROGRESS.md) for phase evidence, the release-candidate CI run listed there, [TEST_PLAN.md](../TEST_PLAN.md) and blueprint §11.

**Verdict: HOLD.** The release candidate builds, passes every automated gate and is packaged, but a public release still needs owner-only gates: real-game evidence, a Nexus Mods decision and approval. Nothing has been published.

## Phase gates

| Phase | Automated / fixture evidence | Still needed from a person |
|---|---|---|
| 00 Planning | PASS: documents merged (PR #2) | — |
| 01 Foundation | PASS | — |
| 02 UI shell | PASS | Visual and accessibility review on Windows |
| 03 Themes | PASS: contrast and DPI screenshots | Review on a real monitor at 100–200% scaling |
| 04 Storage | PASS | — |
| 05 Detection | PASS on fixtures | Scan of a real Steam/Epic install |
| 06 Archives | PASS on synthetic archives | A few real Nexus archives |
| 07 Deployment | PASS | — |
| 08 Classification | PASS on synthetic layouts | Real archives (same check as Phase 06) |
| 09 Installation | PASS; real installs blocked until the Phase 11 check by design | — |
| 10 Lifecycle | PASS on fixture games | — |
| 11 Wukong | PASS on fixtures | **Owner smoke test on a real install (SMOKE_TEST_WUKONG.md)** |
| 12 Nexus Mods | PASS with mocked HTTP | Live check with the owner's own key |
| 13 Downloads | PASS with mocked HTTP | A real "Mod Manager Download" link |
| 14 Updates | PASS with mocked HTTP | A real update check |
| 15 Frameworks | PASS on fixtures | UE4SS / CSharpLoader on a recorded Wukong build |
| 16 Profiles | PASS | — |
| 17 Diagnostics | PASS on fixtures | Confirm where Wukong keeps its saves |
| 18 Stellar Blade | PASS on fixtures | Optional smoke test (SMOKE_TEST_STELLAR_BLADE.md) |

## Release requirements

| Requirement (TEST_PLAN / blueprint §11 / THREAT_MODEL) | Status | Evidence |
|---|---|---|
| Reviewed PRs; every phase merged by the owner | PASS | PR history; Claude never merges |
| Reproducible, documented build | PASS | Pinned SDK (`global.json`), pinned packages with locked restore (lock files now include win-x64), deterministic compile, `tools/package-release.ps1`. Byte-identical zips across runs were not tested (the zip records file times). |
| Artifact SHA-256 | PASS | `SHA256SUMS.txt` next to the zip; `FILES.sha256` inside it, checked after unpacking |
| Signed, or visibly unsigned with no automatic updates | PASS (unsigned) | `-unsigned` file name, `README-FIRST.txt`, RELEASE.md; no self-update code in the app. Signing is an owner decision. |
| Licence notices | PASS | `THIRD-PARTY-NOTICES.md` generated from what ships; allow-list check; 12 components: MIT ×8 (including the .NET and Windows Desktop runtime packs), Apache-2.0 ×4 (SQLitePCLRaw) |
| SBOM | PASS | `ObsidianMM.sbom.cdx.json` (CycloneDX 1.5) with versions, purls, licences and SHA-512 package hashes |
| Secret scan | PASS | gitleaks 8.30.1 over the whole history: no leaks; three made-up test keys allow-listed by exact value in `tests/` only |
| Dependency vulnerability scan | PASS | No known vulnerable packages, direct or transitive |
| Clean Windows install / uninstall | PASS on a CI runner (Windows Server, build 26100) | `tools/test-clean-install.ps1`: two real starts, nothing written to the app folder, nothing left after removal, no `nxm` handler added. **Not yet run on consumer Windows 10/11.** |
| Windows 10/11 support | NOT VERIFIED | CI uses Windows Server; owner check on Windows 10 and 11 needed |
| Keyboard, scaling, contrast | Automated evidence only | Phases 02–03 screenshots and contrast checks; human review pending |
| Performance targets | Measured on a CI runner, not on reference hardware | Startup to first frame 845–858 ms (target < 3 s); working set about 108–111 MB (< 300 MB); idle CPU below what the method resolves, under 0.16% of one core over 10 s (< 1%); theme switch at most 15.9 ms (< 500 ms). Search across 10k records: **not applicable**, since no record search exists yet. Reference hardware is not documented: owner runs `--measure`. |
| No unresolved critical/high security or data-loss defects | PASS, as far as known | No open known issue. Two defects found by CI after early merges are fixed on `main` (#34: removing read-only archives; #36: a pending plan surviving a game switch). No independent security review has been done. |
| Supported game builds verified | **NOT MET** | No real game has been tested; both game profiles stay `IsVerified = false` and installs are dry runs until the per-PC check |
| Nexus Mods registration and policy check | **NOT MET** (owner) | The app uses a personal API key, which is fine for testing; a public app must be registered |
| Artwork rights | PASS | The app ships no game artwork, logos, icons or fonts |
| Owner approval | **NOT MET** | — |

## What would change the verdict

The minimum is:
1. the Wukong smoke test passes;
2. you decide how Nexus Mods is handled (register the app, or label those features as testing-only);
3. the clean-install script passes on a Windows 10 or 11 PC or VM;
4. you approve.

Then the PR that sets the version and changelog can be merged. You create the release yourself (RELEASE.md, "Owner steps").
