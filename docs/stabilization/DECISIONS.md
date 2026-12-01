# Decisions log (stabilization)

Newest last. Each entry says what was decided, why, and what would change it.

## D-001 — S00 is read-only for runtime code (2026-12-01)

- **Decision:** S00 changes documentation only (`CLAUDE.md`, `docs/stabilization/`). No file under `src/`, `tests/`, `installer/`, `tools/` or `.github/` changes.
- **Why:** this is the owner's S00 instruction. A baseline must describe the code as it is.
- **Revisit:** never for S00. S01 onwards changes code under the roadmap rules.

## D-002 — Claude Code is the primary engineer for S00–S10 (2026-12-01)

- **Decision:** Codex is unavailable, so Claude Code does S00–S10. Completed work is not redone when Codex returns.
- **Why:** this is the owner's instruction. HANDOVER.md keeps enough context for any tool to continue.
- **Revisit:** when Codex is available. It takes S11 (independent audit), not a redo.

## D-003 — How findings are classified (2026-12-01)

- **Decision:** every finding is a *Defect*, a *Risk* or *Missing* functionality, with a severity from Critical to Low (definitions in BUG_TRACKER.md). A defect is confirmed by reading the code, but it is only "Reproduced" once a failing test exists. No fix lands without that test.
- **Why:** it keeps "we think" apart from "we showed", which is the owner's rule against unproven claims.

## D-004 — Security sign-off stays pending until an independent review (2026-12-01)

- **Decision:** SECURITY_AUDIT.md is a self-review. Release readiness needs S11 by another reviewer.
- **Why:** the same assistant wrote and reviewed much of the code.

## D-005 — "OG branding" and the eighth theme need an owner spec (2026-12-01)

- **Decision:** S08 doesn't start until the owner provides or approves:
  - the logo, with confirmation of the rights to it;
  - a definition of the eighth theme.
- **Why:** neither is defined anywhere in the repository. The app has seven themes and no icon. Inventing a brand would be guessing, and artwork rights are a release gate.

## D-006 — Uninstall keeps user data (carried over from the installer PR #39)

- **Decision:** the uninstaller removes the program, the shortcuts and our `nxm://` handler, and keeps `%LOCALAPPDATA%\ObsidianMM`.
- **Why:** that folder holds game-file backups and save snapshots, and deleting them silently could lose data.
- **Revisit:** if the owner wants an opt-in "also delete my data" checkbox (S07).

## D-007 — Installer never wildcard-deletes (carried over from PR #39)

- **Decision:** the installer has no pre-install `{app}\*` delete. Stale-file clean-up (RISK-007) must use the previous version's file manifest (S07).
- **Why:** a wildcard delete against a wrong folder would destroy unrelated files.
