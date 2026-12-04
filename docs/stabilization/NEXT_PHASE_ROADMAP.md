# Next-phase roadmap (after CQA-02, 2026-12-02)

Where ObsidianMM stands, what the next phase must close, and which agent should do each part. This file plans the
work. [ROADMAP.md](ROADMAP.md) stays the gate table for S00–S11, and [HANDOVER.md](HANDOVER.md) stays the ledger.
The rules in [AGENTS.md](../../AGENTS.md) and [CLAUDE.md](../../CLAUDE.md) still apply to every item below.

## 1. Where the project stands

| Area | State | Evidence |
|---|---|---|
| Build phases 00–19 | Complete | docs/history/PROGRESS.md |
| Stabilization S00–S06 | **PASS** (merged, before/after CI runs) | ROADMAP.md gate table |
| S07 installer | Installer work complete. Release HOLD for production signing | #41, #100 |
| S08 logo and eighth theme | **PASS** | PR #100; run 47140244795 |
| S09 performance | HOLD: `--measure` on the owner's reference PC | run 46746668270 (57 ms / 10,000 mods on CI) |
| S10 real-world | HOLD: owner diagnostics record Wukong mod operations. In-game mod loading and consumer Windows installer checks are pending | MISS-001, MISS-008 |
| S11 independent audit | Not started | D-002, D-004 |
| CQA-01 repairs (fd7320c) | **Verified on Windows** after CI was restored: main run 46868214049 at a4465e6 (contains CQA-01 and #61) passed build, formatting, 943 tests (Core 198, Desktop 159, Integration 586), the startup self-check, screenshots and the installer checks. The earlier run 46852994853 never started (billing) | TEST_MATRIX.md, "CQA-01" |
| CQA-02 (this audit) | Partly verified; see section 2 | TEST_MATRIX.md, "CQA-02" |

Size: about 37,500 lines of C# in 7 projects and 3 test projects (652 test methods, more cases through theories). The
architecture is sound: one journaled writer for game folders, re-checks before every write, an undo that inspects the
disk, strict archive limits, DPAPI secrets, redacted logs and a reproducible release pipeline.
The remaining release checks include a confirmed mod load in Wukong and the consumer Windows install and upgrade checklist. (This file first said
the last two merges had never run on Windows; that was out of date when it was written: main run 46868214049 at
a4465e6 had passed every job. Corrected on 2026-12-02.)

## 2. What CQA-02 checked and changed

Checked in a Linux workspace with the .NET 10.0.115 SDK. NuGet is blocked there, so only projects without package
references could be built.

| Check | Result |
|---|---|
| Build `Core`, `Application`, `Deployment`, `Games`, `Providers` (warnings as errors, repo analyzers) | **PASS**, including the CQA-01 Deployment changes |
| `Infrastructure` (packages stripped, so only non-package errors count) | No errors other than the missing package types |
| `Desktop` (WPF), `Integration.Tests`, `Desktop.Tests` | **Not built**: they need NuGet packages and WPF reference packs |
| `dotnet format --verify-no-changes` (whitespace, whole repo; full format on the 5 buildable projects) | **PASS** |
| `Core.Tests`, run with a minimal xunit stand-in | **199 / 199 pass** after the fixes (CQA-01 reported 198 plus the 1 new case); the new case fails on `main` (198 / 199) |

Fixes (details in BUG_TRACKER.md, "CQA-02"):

1. **BUG-008 (Medium, crash).** A check started from Downloads or Nexus skipped My Mods' busy guard. Two overlapping
   checks shared one cancellation source. The first to finish disposed it and set it to null, and the second then threw
   inside the shell's `async void` handler, which closes the app. A check started during an install also cleared the
   busy flag of the running install. `CheckAsync` now refuses while My Mods is busy and logs why. A test was added in
   `MyModsViewModelTests`; it passed on Windows (run 46882664777). The page now also shows why a check was refused.
2. **BUG-009 (Low, crash).** If Windows refused to start the archive worker (CQA-01), `Win32Exception` escaped every
   handler. It is now a normal refusal: "nothing was unpacked". The failure path has no test.
3. **RISK-009 (Low, hardening).** In .NET, `$` also matches just before a trailing newline. The download-key pattern
   (applied after URL decoding, so `%0A` gets through), the secret-name pattern and the profile-file hash pattern all
   accepted a value ending in `\n`. They are now anchored with `\z`. Shown failing before and passing after
   (`ProfileManifestTests`; the new `NexusTests` case passed on Windows, run 46882664777).
4. **RISK-010 (Low, hardening).** When an `nxm://` link is on the command line, ObsidianMM now ignores `--measure`,
   `--screenshots`, `--self-check`, `--archive-worker` and `--unregister-nxm-handler`. A link comes from a web page, and
   two of these switches write files to a path given on the command line. No automated test.

## 3. The next phase: "V1 release candidate", in order

Each step has a gate. Don't start a step until the one before has passed, except where it says *in parallel*.

### Step 1: Verify CQA-02 on Windows CI (blocking)
- CI works again (main run 46868214049, 2026-12-02 11:08 UTC), and CQA-01 passed in it.
- Open one draft PR containing CQA-02 (#62). Read every job log: build, format, all three test projects, `--self-check`,
  setup, MSI and zip tests, and the NXM registry tests.
- **Done:** PR #62, run 46882664777, all jobs green with 947 tests.
- **Gate:** the run is green with at least 943 tests plus the CQA-02 additions, and its run id is recorded in
  TEST_MATRIX.md.

### Step 2: Close what CQA-01 left open (after step 1)
- **Done in CQA-03 (PR #64, D-022, BUG-010).** **Journal-before-write for temporary files.** `DeploymentCoordinator.WriteTemporary` copies the file first and only
  then journals `temporary-written`. A crash between the two leaves a hidden `.omm-<guid>.tmp` in the mods folder
  that recovery does not know about. `RestoreBackup` (used during recovery) writes an unjournaled temporary file too.
  Journal the id before the copy, and decide (D-0xx) what recovery does with a partial temporary file whose name was
  journaled. Write the test first with a new fault point between the copy and the append.
- **Done in PR #67 (BUG-011).** `ArchiveWorker` bounds the shutdown wait and reports staging it preserves. [Windows CI](https://github.com/Agent690/ObsidianMM/actions/runs/46912676640) passed.
- **Done in PR #66 (BUG-012).** Diagnostics reports SQLite and database integrity errors during retry, keeps backups, and re-enables Retry. [Windows CI](https://github.com/Agent690/ObsidianMM/actions/runs/46912680331) passed.
- **Done in `docs/archive-worker-wording` (2026-12-03), after #69 was reverted in #70.** **SECURITY_AUDIT §10 is stale.** It still says archive parsing runs in-process. Since CQA-01 it runs in a worker
  process with the same rights: separate, but not a sandbox. Update the wording and the THREAT_MODEL coverage row.
- **Done in PR #68 (RISK-012).** GitHub Actions are pinned to commit SHAs, and the manual draft disables setup-dotnet caching. [Windows CI](https://github.com/Agent690/ObsidianMM/actions/runs/46911455678) passed.

### Step 3: Owner-dependent holds, in parallel with step 2
- S08 and the installer icon were completed in PR #100.
- S09: run `ObsidianMM.exe --measure` twice on the reference PC (from the step 1 run's zip).
- MISS-002: decide between Nexus app registration (OAuth with PKCE, NEXUS_SIGN_IN_DESIGN.md) and "personal key,
  testing only".
- MISS-003: production signing is pending. The owner chose to keep the unsigned draft private.

### Step 4: S10 real-world testing (needs steps 1 and 2 green)
- Wukong smoke test (docs/guides/SMOKE_TEST_WUKONG.md) on the owner's PC; Stellar Blade optional.
- Installer and zip scripts on consumer Windows 10 and 11.
- Turn every finding into a test, a fix or a documented limitation. Flip `IsVerified` only with that evidence.

### Step 5: S11 independent audit (after step 4)
- A reviewer that did not write S01–S10 or CQA-02 re-runs the evidence, with SECURITY_AUDIT.md as the checklist.
- **Gate:** sign-off, or findings filed in BUG_TRACKER.md.

### Step 6: Release candidate
- RELEASE_CHECKLIST.md, every box with a run id. Set the version and move the CHANGELOG entries.
  "Draft release" (owner-run) produces the draft. Only the owner publishes.

### Later (post-V1 backlog, not in this phase)
- MISS-007: a reviewed UE4SS / LogicMods profile for Stellar Blade.
- **Done in PR #116 (low integrity and a job object):** a restricted-token sandbox for the archive worker (THREAT_MODEL
  "restricted parser worker"). An AppContainer, which would also block reading the user's files and the network, is not
  done.
- More game profiles, only through the ARCHITECTURE.md recipe and with fixtures.

## 4. Who does what: Codex and Claude Code

**Decision (2026-12-02):** the owner kept D-002 and this section's split. Two handover files proposed instead making
Claude Code the product and branding lead and Codex the security lead (Deployment, Infrastructure, Providers, installer,
workflows); that split was considered and not adopted. AGENT_WORKFLOW.md stays as it is.

The two agents work differently. Assign by those differences, not by habit. One writer per branch
(development/AGENT_WORKFLOW.md) still applies.

| | **Claude Code** | **Codex (cloud tasks)** |
|---|---|---|
| Reads | `CLAUDE.md`, then `AGENTS.md` | `AGENTS.md` (also its lint and test commands) |
| Runs where | Interactive, either on the owner's Windows PC (full build, WPF, `--self-check`, real games with approval) or in a cloud workspace with **no NuGet** (CI is the compiler there) | A Linux container per task. The setup script has internet, so it can install the .NET 10 SDK and restore NuGet; agent-phase internet is off by default. No WPF runtime and no Windows APIs (DPAPI, registry, file handles) |
| Best at here | Long, test-first, cross-cutting changes that need judgement and the owner in the loop; recovery and safety semantics; reading CI logs and iterating; documents and decisions | Many small, independent, well-specified tickets in parallel, each producing a PR diff; independent review of code it did not write |
| Weak at here | Running .NET in the cloud workspace; reviewing its own work (D-002) | Anything needing Windows to verify; long ambiguous design work; real-game runs |

**Original assignments and remaining work:**

| Item | Agent | Why |
|---|---|---|
| Step 1: read the CI logs and fix first-run failures in CQA-01 and CQA-02 | **Claude Code** | Iterating on Windows CI output across several files; owns the CQA-02 changes |
| Step 2: journal-before-write for temporary files, plus the fault-point test | **Claude Code** | Recovery semantics; needs a decision record and test-first discipline |
| Step 2: bounded wait in `ArchiveWorker`; `RetryRecoveryAsync` error coverage | **Codex** | Small, specified, testable with fakes |
| Step 2: SECURITY_AUDIT §10 wording; pin actions to SHAs | **Codex** | Mechanical; reviewable as one diff |
| Step 3 owner holds | Owner | Cannot be delegated |
| Step 4 S10 smoke tests on the owner's PC | **Claude Code (local, on Windows)** with the owner | Needs the real machine, the games and approval at every step |
| Step 5 S11 independent audit | **Codex** (or a human) | Did not write S01–S10 or CQA-02, as D-002 requires |
| Backlog: one ticket per game profile, theme or fixture | **Codex** | Parallel, self-contained |

**A Codex environment for this repository.** Use this setup script (it runs with internet), so Codex can build and
test everything except the Windows-only parts:

```bash
# Install the SDK pinned by global.json, then restore with the committed lock files.
curl -sSL https://dot.net/v1/dotnet-install.sh | bash -s -- --jsonfile global.json --install-dir "$HOME/.dotnet"
export PATH="$HOME/.dotnet:$PATH"
dotnet restore ObsidianMM.slnx --locked-mode
```

Then, in AGENTS.md or the task text: "Build with `dotnet build ObsidianMM.slnx -c Release --no-restore`. Run
`dotnet test tests/ObsidianMM.Core.Tests` and `tests/ObsidianMM.Integration.Tests`. Report Windows-only tests as not
verified, never as passed. Windows CI is the final word." Check which Integration tests skip or fail on Linux before
relying on them.

**Hand-offs.** Each agent ends its branch with a HANDOVER.md entry in the template from
development/AGENT_WORKFLOW.md. The other agent starts by reading it. Codex never merges; Claude Code never reviews its
own phase for S11.
