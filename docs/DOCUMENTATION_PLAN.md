# Documentation inventory and migration plan (Phase A)

Status: **proposal, awaiting owner approval.** Nothing has been moved or rewritten yet. This is Phase A of the
documentation brief ("ObsidianMM — professional documentation engineering"): inventory first, then changes in
small commits only after approval.

Owner choices already made (2026-12-02): a few plain topic folders, no number prefixes; keep decision D-002 (Claude
Code does S00–S10, Codex the S11 independent audit); the eighth theme stays undefined for now (D-005).

## 1. Snapshot

| Item | Value |
|---|---|
| Branch | `docs/professional-organization`, from `main` at 5116e0c (merge of #57) |
| Working tree | clean |
| Open pull requests | **#45** "Stabilization/s07 distribution": stale. Its two commits are older copies of S07 work that reached `main` through #41 and #42 under other commit ids. Proposed: the owner closes it |
| Documents | 33 Markdown files (inventory below); about 172 KB in `docs/`, 105 KB of it `PROGRESS.md` |

## 2. Inventory

State: **current** (matches the code), **stale** (contradicts the code or later decisions), **spec** (V3.3
requirements, normative; implementation status varies), **history** (a record kept as written).

| File | Purpose | State | Findings |
|---|---|---|---|
| `README.md` | Overview, download, build, status | current, one stale word | F1 |
| `CHANGELOG.md` | Merged changes | stale header | F12 |
| `CONTRIBUTING.md` | How to contribute | current | — |
| `SECURITY.md` | Reporting, scope, design | current | needs residual-risk link (F9) |
| `LICENSE` | GPL-3.0, verbatim (SHA-256 `3972dc97…6986`) | current | never edited |
| `NOTICE.md` | Third-party notices | current | — |
| `AGENTS.md` | Binding contract for coding agents | **stale** | F3, F4 |
| `CLAUDE.md` | Claude-specific instructions | current | conflicts with AGENTS.md on the ledger (F3) |
| `.github/PULL_REQUEST_TEMPLATE.md` | PR form | current | — |
| `branding/README.md` | Placeholder icon | current | — |
| `tools/README.md` | Build and release scripts | current | — |
| `docs/README.md` | Documentation index | current | to be updated with any move |
| `docs/ARCHITECTURE.md` | Layers, conventions, recipes | **stale** | F2 |
| `docs/DEVELOPMENT_BLUEPRINT.md` | Scope, data model, workflow | spec | F6 |
| `docs/DESIGN_SYSTEM.md` | Tokens, themes, layout | spec, partly stale | F5 |
| `docs/SMART_MOD_ENGINE.md` | Detection, install modes, queue | spec (one dense paragraph) | F6 |
| `docs/THREAT_MODEL.md` | Obsidian Shield controls | spec (one dense paragraph) | F6 |
| `docs/TEST_PLAN.md` | Required tests and gates | spec (one dense paragraph) | F6 |
| `docs/GAME_COMPATIBILITY.md` | Games and evidence | current, unstructured | F8 |
| `docs/RELEASE.md` | Packages, signing, owner steps | current, one stale word | F1 |
| `docs/SMOKE_TEST_WUKONG.md` | Owner's first real-game check | current | — |
| `docs/SMOKE_TEST_STELLAR_BLADE.md` | Optional second check | current | — |
| `docs/PROGRESS.md` | Phases 00–19 evidence | history | keep as written |
| `docs/CODEX_PHASES.md` | Original 00–19 prompts | history | keep as written |
| `docs/RELEASE_AUDIT.md` | Phase 19 gate snapshot | history | keep; already marked superseded |
| `docs/stabilization/HANDOVER.md` | Current state, next step | current | becomes the single ledger (F3) |
| `docs/stabilization/ROADMAP.md` | S00–S11 scope | **stale** | F13 |
| `docs/stabilization/BUG_TRACKER.md` | Findings with evidence | current | F14 |
| `docs/stabilization/DECISIONS.md` | D-001 to D-021 | current | — |
| `docs/stabilization/TEST_MATRIX.md` | CI results per phase | current | — |
| `docs/stabilization/RELEASE_CHECKLIST.md` | Release gates | current | — |
| `docs/stabilization/SECURITY_AUDIT.md` | Controls mapped to code | current, gaps | F9 |
| `docs/stabilization/NEXUS_SIGN_IN_DESIGN.md` | S04 design note | current (proposal) | — |

## 3. Findings

Each finding names its evidence. Nothing here has been changed yet.

- **F1. The zip is called "portable", but it keeps its data in `%LOCALAPPDATA%\ObsidianMM`.** The clean-install
  test checks exactly that ("data under %LOCALAPPDATA%\ObsidianMM", `tools/release/test-clean-install.ps1`).
  Wording in: `README.md` (download table), `docs/RELEASE.md` L15 and L39, and three release scripts that write the
  user-facing `README.txt`: `tools/release/package-release.ps1` L91, `assemble-release.ps1` L8 and L96,
  `write-release-manifest.ps1` L31. Proposed wording: "no installer; keeps its data in %LOCALAPPDATA%\ObsidianMM".
  The scripts are build tooling, not runtime code, but changing them changes release output: **owner approval
  needed** to include them.
- **F2. `ARCHITECTURE.md` describes the code before S06 and S09.** L39 still lists My Mods partial files (now four
  child view models, D-019); L73 points new screenshots at `ShellHarness.cs` (now one file per page, MAINT-002).
- **F3. Two progress ledgers.** `AGENTS.md` requires `docs/PROGRESS.md` for every phase; `CLAUDE.md` and all S-phase
  work use `docs/stabilization/` (HANDOVER, BUG_TRACKER, TEST_MATRIX). Proposed: `PROGRESS.md` stays the closed record
  of phases 00–19; `HANDOVER.md` is the one current ledger; AGENTS.md says so.
- **F4. `AGENTS.md` says "Follow the 00–19 phase numbering"**, superseded by S00–S11.
- **F5. `DESIGN_SYSTEM.md`** describes a layout around a "Black Myth: Wukong game hero" (an owner-approved concept
  image), while the brief asks for game-independent branding. It also lists seven palettes only, which matches the
  code (`ThemeCatalog.cs`); the eighth theme and the logo are undefined (D-005, MISS-004). **Owner decision:** keep
  the game hero as a page element, or drop it from the spec.
- **F6. The three V3.3 specs are single dense paragraphs**, and some of what they require is not implemented
  (section 4). Proposed: reflow them into short lists without changing their meaning, and add an "Implementation
  status" list to each that points at code, tests or the bug tracker. Requirements are never deleted or softened.
- **F7. About 25 comments in `src/` cite these documents by name**, for example `app.manifest` (THREAT_MODEL.md),
  `ThemeCatalog.cs` (`docs/DESIGN_SYSTEM.md`) and `Schema.cs` (DEVELOPMENT_BLUEPRINT.md); also `installer/ObsidianMM.iss`,
  two workflows and CODEOWNERS (`docs/RELEASE.md`, `docs/THREAT_MODEL.md`). Moving these documents would require
  editing runtime source files, which the brief forbids. **They stay where they are.**
- **F8. `GAME_COMPATIBILITY.md`** mixes the candidate list with phase notes. It lacks the per-game fields the brief
  asks for (adapter id, detection rules, paths, protected paths, saves, evidence, last verified build). The facts
  exist in `ObsidianMM.Games/Profiles/*` and its tests.
- **F9. `SECURITY_AUDIT.md`** has no section on framework and native code (DLL/Lua), no residual-risk list, and
  does not name path traversal explicitly. These are covered by code and tests, but not mapped.
- **F10. No user guide.** The smoke tests are owner checks, not a manual.
- **F11. Missing standard files:** `SUPPORT.md` (where to get help; issue forms exist). `CODE_OF_CONDUCT.md` needs
  a contact for reports, which only the owner can give: **owner input needed**.
- **F12. `CHANGELOG.md`** says evidence is in `docs/PROGRESS.md`; since S00 it is in `docs/stabilization/`.
- **F13. `ROADMAP.md` status column is from S00** ("Planned", "Ready to start") and lacks the per-phase fields the
  brief asks for: prerequisites, affected components, risks, required tests, acceptance, agent, PASS/HOLD gate.
- **F14. `BUG_TRACKER.md`** has no root cause or affected-commit fields; most of that is in each phase's PR and
  TEST_MATRIX. Proposed: add both, filled from the merged PRs, and "not recorded" where it was not.

## 4. Feature status (from code and tests, not from the specs)

| Feature | Status | Evidence |
|---|---|---|
| Wukong and Stellar Blade detection (Steam, Epic, manual) | implemented, fixture-tested | `DetectionTests`, `StellarBladeTests` |
| Archive staging with limits and Defender scan | implemented, fixture-tested | `ArchiveStagerTests`, `ArchiveCorpusTests` |
| Safe Install, Smart Auto (opt-in rules), Advanced Manual | implemented, fixture-tested | `InstallServiceTests`, `InstallPolicyTests` |
| Security profiles Balanced and Maximum | implemented | `SecurityProfile` in `InstallPolicy.cs` |
| Journaled deployment, backups, ownership, recovery | implemented, fixture-tested | `DeploymentTests`, `CrashRecoveryTests` |
| Lifecycle, Vanilla Mode, undo, bulk runs | implemented, fixture-tested | `LifecycleTests` |
| Per-PC verification check | implemented, fixture-tested; **real game not verified** | `WukongWorkflowTests`; SMOKE_TEST_WUKONG.md pending |
| UE4SS and CSharpLoader (Wukong) | implemented, fixture-tested; real game not verified | `FrameworkTests` |
| Profiles, test profiles, Last Known Good, export/import | implemented, fixture-tested | `ProfileTests` |
| Nexus (personal key, nxm, downloads, MD5 check, updates) | implemented, tested against simulated Nexus only | `NexusTests`, `UpdateTests` |
| Watched download folders | implemented, fixture-tested | `DownloadFolderWatcherTests` |
| Diagnostics (Mod Doctor, save snapshots, storage) | implemented, fixture-tested | `DiagnosticsTests`, `SaveBackupTests` |
| Installed-mod search | implemented, measured on CI (57 ms with 10,000 mods) | `InstalledModsSearchTests`, run 46746668270 |
| Setup, zip, MSI | implemented, install-tested in CI | `test-installer.ps1`, `test-msi.ps1`, `test-clean-install.ps1` |
| Seven themes | implemented, contrast-tested | `ThemeCatalogTests` (Core `ThemeTests.cs`) |
| Eighth theme, final logo | **not defined** | D-005, MISS-004 |
| Code signing | path built; **no certificate** | MISS-003 |
| Nexus OAuth sign-in | design only | NEXUS_SIGN_IN_DESIGN.md, MISS-002 |
| ClamAV/YARA, hash reputation (THREAT_MODEL "optional") | **not implemented** | no code |
| Restricted parser worker (THREAT_MODEL "consider") | **not implemented** | no code |
| Adopting existing unmanaged mods (SMART_MOD_ENGINE) | **not implemented** | no code; unmanaged files are only protected |
| Thumbnails and image decoding limits | **not implemented** (no images are shown) | no code |
| Automatic app updates | **deliberately absent** | SECURITY.md, THREAT_MODEL |
| Other games (WUCHANG, Phantom Blade Zero, Cyberpunk, …) | candidates only | GAME_COMPATIBILITY.md |
| Stellar Blade `LogicMods` / UE4SS | **unsupported** | MISS-007 |

## 5. Proposed structure

The documents cited from code stay in place (F7). New and moved documents go into four plain folders. Root files
stay in the root.

```text
README.md  CHANGELOG.md  CONTRIBUTING.md  SECURITY.md  SUPPORT.md (new)  CODE_OF_CONDUCT.md (needs owner contact)
AGENTS.md  CLAUDE.md  LICENSE  NOTICE.md
docs/
├─ README.md                  index (updated)
├─ ARCHITECTURE.md            stays (cited from code); updated + Mermaid diagrams
├─ DEVELOPMENT_BLUEPRINT.md   stays (cited from code); unchanged requirements, status note
├─ DESIGN_SYSTEM.md           stays (cited from code); themes as implemented, branding inputs listed
├─ SMART_MOD_ENGINE.md        stays (cited from code); reflowed + implementation status
├─ THREAT_MODEL.md            stays (cited from code, CODEOWNERS); reflowed + implementation status
├─ TEST_PLAN.md               stays; reflowed + where each gate is tested
├─ GAME_COMPATIBILITY.md      stays (cited from code); one table per game + candidates
├─ RELEASE.md                 stays (cited from installer and workflows); wording fix (F1)
├─ CODEX_PHASES.md            stays (cited from PageCatalog.cs); history
├─ guides/                    new: for people using ObsidianMM
│  ├─ USER_GUIDE.md           new: first start, adding a game, checking and installing, undo, backups
│  ├─ SMOKE_TEST_WUKONG.md    moved
│  └─ SMOKE_TEST_STELLAR_BLADE.md  moved
├─ development/               new: for people changing ObsidianMM
│  ├─ GITHUB_WORKFLOW.md      new: branches, CI, reviews, releases, tags, rollback (no settings changed)
│  └─ AGENT_WORKFLOW.md       new: Claude Code and Codex roles per D-002, one writer per branch, handover template
├─ history/                   new: closed records, kept as written
│  ├─ PROGRESS.md             moved (phases 00–19)
│  └─ RELEASE_AUDIT.md        moved (Phase 19 snapshot, marked superseded)
└─ stabilization/             stays; ROADMAP and BUG_TRACKER completed (F13, F14); SECURITY_AUDIT gaps filled (F9)
```

Why these four folders, not the brief's thirteen: the documents cited from code cannot move, so thirteen folders
would leave most of them outside their category. Security stays split between the normative `THREAT_MODEL.md`, the
evidence in `stabilization/SECURITY_AUDIT.md` and the public `SECURITY.md`, linked both ways, without a fourth copy.

## 6. Migration map

| From | To | Action | Links to update |
|---|---|---|---|
| `docs/SMOKE_TEST_WUKONG.md` | `docs/guides/` | `git mv` | 9 files |
| `docs/SMOKE_TEST_STELLAR_BLADE.md` | `docs/guides/` | `git mv` | 6 files |
| `docs/PROGRESS.md` | `docs/history/` | `git mv`; content untouched | 9 files |
| `docs/RELEASE_AUDIT.md` | `docs/history/` | `git mv`; content untouched | 6 files |
| everything else | — | stays; edited in place where a finding says so | — |

Links inside `PROGRESS.md` and `RELEASE_AUDIT.md` that point elsewhere get their relative path fixed and nothing
else. CI checks every relative link (`tools/dev/test-doc-links.ps1`).

## 7. Work plan after approval (small commits, one pull request)

1. Correct stale facts: F1 (documents; scripts only if approved), F2, F3, F4, F12.
2. Moves from section 6, with link updates.
3. `ARCHITECTURE.md`: the ten Mermaid diagrams the brief lists, each drawn from named source files and labelled
   implemented or proposed.
4. `GAME_COMPATIBILITY.md`: one table per bundled game; candidates and the Universal Game Adapter idea marked as
   proposals.
5. Specs reflowed with implementation status (F6); `SECURITY_AUDIT.md` gaps (F9).
6. `stabilization/ROADMAP.md` and `BUG_TRACKER.md` completed (F13, F14); `development/AGENT_WORKFLOW.md` with the
   handover template; `development/GITHUB_WORKFLOW.md`.
7. `guides/USER_GUIDE.md`, `SUPPORT.md`; `CODE_OF_CONDUCT.md` once the owner gives a contact.
8. Quality-control report: links (CI), source paths named in documents (script), Mermaid syntax (**NOT RUN**
   unless a renderer can be installed; CI does not check it), a diff check that no file under `src/` or `tests/`
   changed, and the CI run id.

## 8. Owner decisions needed

1. Approve this plan, or change it.
2. Close stale PR #45.
3. F1: may the three release scripts change the word "portable" in the generated `README.txt`?
4. F5: keep the "game hero" in DESIGN_SYSTEM.md as a page element, or remove it?
5. F11: a contact for CODE_OF_CONDUCT.md (an email address or a GitHub username), or skip that file for now.
6. Branding inputs for S08 (unchanged): logo artwork and rights, and the eighth theme's definition.
