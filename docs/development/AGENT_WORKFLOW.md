# Working with coding agents

ObsidianMM is developed with coding agents under the owner's review. [AGENTS.md](../../AGENTS.md) is the contract every
agent follows; [CLAUDE.md](../../CLAUDE.md) adds Claude-specific instructions and never relaxes it. This page explains
who does what, and the handover every phase ends with.

## Roles (DECISIONS D-002)

| Who | Does | Doesn't |
|---|---|---|
| **Owner** | Starts each phase ("start next step"), answers decisions, reviews and merges, runs anything on a real game or real saves, provides certificates, keys and artwork | — |
| **Claude Code** | Stabilization phases S00–S10: tests, fixes, refactoring, documentation, game adapters, the evidence in `docs/stabilization/` | Merge, publish, sign, enter keys or passwords, run against a real game without approval |
| **Codex** | S11: the independent final audit of S01–S10, using [SECURITY_AUDIT.md](../stabilization/SECURITY_AUDIT.md) as the checklist and re-running the evidence | Redo finished phases |

On 2026-12-02 the owner kept D-002 rather than move security, bug fixing and release verification to Codex. If one
agent is unavailable, the other may do its work, but a review by the same agent that wrote the code doesn't count as
independent: S11 stays open until someone else does it (D-004).

## Rules that keep agents from colliding

- **One phase at a time, one branch per phase, one writer per branch.** An agent never pushes to a branch another
  agent is working on.
- **One current ledger:** [stabilization/HANDOVER.md](../stabilization/HANDOVER.md). [history/PROGRESS.md](../history/PROGRESS.md)
  is the closed record of phases 00–19.
- **Read before writing:** HANDOVER.md, the [roadmap](../stabilization/ROADMAP.md), the
  [bug tracker](../stabilization/BUG_TRACKER.md) and `git status`. Work already merged is not redone.
- **Evidence or nothing:** every claim names a CI run, a file and line, or a test. Anything that wasn't checked is
  written "not verified" or "NOT RUN".
- **Stop at the end of a phase:** update the documents, push, open or update the pull request, and wait for the owner.

## A phase, step by step

1. The owner says to start. The agent reads the documents above and creates the branch from `main`.
2. **Tests first:** the failing tests go in their own commit and pull request push, so the "before" CI run is on record.
3. The fix, in small commits, each verified by CI.
4. The evidence goes into HANDOVER.md (using the template below), BUG_TRACKER.md and TEST_MATRIX.md, plus DECISIONS.md,
   RELEASE_CHECKLIST.md and CHANGELOG.md where they apply.
5. The pull request into `main` is marked ready. The owner reviews and merges; the agent stops.

## Handover template

Copy this to the top of [HANDOVER.md](../stabilization/HANDOVER.md) at the end of every phase, and fill in every line.
Write "none" or "not verified" rather than leaving a line out.

```markdown
## Where things stand (end of SNN, YYYY-MM-DD)

- **Agent:** Claude Code | Codex | other
- **Phase:** SNN, name
- **Branch:** stabilization/sNN-name
- **Starting commit:** main at <sha>
- **Latest commit:** <sha>
- **Pull request:** #NN (draft | ready | merged)
- **Completed:** what was done, one line each
- **Changed files:** the main paths (the pull request has the full list)
- **Confirmed defects:** IDs from BUG_TRACKER, with the failing "before" run
- **Tests:** exact commands or CI jobs, and results: run <id> before (N fail), run <id> after (N pass)
- **Remaining problems:** what is still open, and why
- **Security risks:** new or changed residual risks, or "none"
- **Next required action:** who does what next
- **Owner approval:** waiting | given on YYYY-MM-DD
```
