# CLAUDE.md

Instructions for Claude Code in this repository. AGENTS.md is the binding contract for every coding agent; this file adds what Claude needs to work here and never relaxes it.

## Read first

1. [AGENTS.md](AGENTS.md): the rules.
2. [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md): layers, conventions, and recipes for games, pages, settings, migrations and providers.
3. [docs/stabilization/HANDOVER.md](docs/stabilization/HANDOVER.md): the current phase and the next step.
4. [docs/stabilization/ROADMAP.md](docs/stabilization/ROADMAP.md) and [BUG_TRACKER.md](docs/stabilization/BUG_TRACKER.md): what each phase must close.

## Current track

**Stabilization S00–S11.** S00 (baseline audit) and S07 (distribution, run ahead by owner waiver, DECISIONS D-008) are merged. **S01 is next. Do not start it until the owner says so.**

## Non-negotiables

- One phase at a time, on its own branch: `stabilization/sNN-<name>`. Never commit to `main`.
- **Never** merge a PR, publish a release, sign anything or run code against a real game or real saves without the owner's explicit approval.
- **Never** enter API keys or passwords, bypass security controls or weaken a test to make it pass.
- Write a failing test before fixing a defect. Every claim in a document needs evidence: a CI run id, a file and line, or a test name. If something wasn't verified, say "not verified".
- Only `DeploymentCoordinator` writes mod files into game folders. The only other writer is save restore (`SaveBackupService`), limited to the profile's save folders, which for Wukong can sit inside the game folder. Don't add a third.
- Tests use temporary fixture folders only.
- At the end of each phase: update HANDOVER.md, BUG_TRACKER.md and TEST_MATRIX.md, push a checkpoint, then stop.

## Building and testing

There is no .NET SDK in Claude's cloud workspace, so CI on Windows is the compiler. Push the branch, open a (draft) pull request, which is what starts `.github/workflows/ci.yml`, then read the job logs (HANDOVER.md, "How to work in this repository"). Locally on Windows: `build.bat`, or the commands in docs/stabilization/TEST_MATRIX.md.

## Style

- File-scoped namespaces; `System` usings first, then sorted.
- Warnings are errors; `dotnet format` must leave no changes.
- User-facing text is plain, specific and calm. Say what will happen and what was kept.
