# ObsidianMM documentation

## Start here

- **Installing a build?** Compare the [download, installed build and CI candidate](stabilization/CURRENT_STATUS.md) before following the user guide.
- **Working on vNext?** Check [merged changes](stabilization/CURRENT_STATUS.md#merged-vnext-changes), then read the [adapter and compatibility rules](ARCHITECTURE.md#adapter-and-compatibility-rules).
- **Reviewing a change?** Match its commit to the [test matrix](stabilization/TEST_MATRIX.md) and check the [release gates](stabilization/RELEASE_CHECKLIST.md) separately.

| Document | Purpose |
|---|---|
| [User handbook](guides/README.md) | Start here: quick start, use cases and troubleshooting |
| [Quick start](guides/QUICK_START.md) | Safely preview a first archive |
| [Use cases](guides/USE_CASES.md) | Practical mod and profile management, backups and recovery |
| [Features and availability](FEATURES.md) | Public-source behavior, released-build limits and evidence |
| [Troubleshooting](guides/TROUBLESHOOTING.md) | Diagnose issues and preserve recovery evidence |
| [User guide](guides/USER_GUIDE.md) | Page-by-page instructions |
| [Current status](stabilization/CURRENT_STATUS.md) | Latest verified main, test and installed builds; open release gates |
| [Release checklist](stabilization/RELEASE_CHECKLIST.md) | Current release gates and evidence required for sign-off |
| [Architecture](ARCHITECTURE.md) | How the code is organised, ten diagrams drawn from the code, and recipes for adding a game, page, setting, migration or provider |
| [Release policy](RELEASE.md) | The three packages, the release folder, signing, the draft-release workflow and the owner's steps |

## Stabilization track (S00–S11)

| Document | Purpose |
|---|---|
| [Roadmap](stabilization/ROADMAP.md) | What each phase must close |
| [Next-phase roadmap](stabilization/NEXT_PHASE_ROADMAP.md) | Earlier CQA follow-up plan and repair evidence |
| [Bug tracker](stabilization/BUG_TRACKER.md) | Defects, risks, missing items, each with its evidence and target phase |
| [Security audit](stabilization/SECURITY_AUDIT.md) | S00 self-review of every control against the threat model |
| [Test matrix](stabilization/TEST_MATRIX.md) | Real CI results per phase, and test coverage by area |
| [Decisions](stabilization/DECISIONS.md) | Owner and design decisions (D-001 onward) |
| [Stabilization handover](stabilization/HANDOVER.md) | Implementation notes, validation evidence, and unresolved follow-ups |
| [Nexus sign-in design](stabilization/NEXUS_SIGN_IN_DESIGN.md) | S04 design note: registering ObsidianMM and signing in with OAuth |

## Specifications

| Document | Purpose |
|---|---|
| [Development blueprint](DEVELOPMENT_BLUEPRINT.md) | Product scope, data model, deployment workflow |
| [Design system](DESIGN_SYSTEM.md) | Obsidian Glass UI, tokens, themes, layout, and accessibility rules |
| [Smart Mod Engine](SMART_MOD_ENGINE.md) | Detection, classification, Safe Install / Smart Auto / Manual, task queue; implementation status |
| [Threat model](THREAT_MODEL.md) | Obsidian Shield: assets, trust boundaries, mandatory controls; implementation status |
| [Test plan](TEST_PLAN.md) | Required tests and release gates |
| [Game compatibility](GAME_COMPATIBILITY.md) | One table per supported game (paths, formats, saves, evidence) and the candidates |

## Guides

| Document | Purpose |
|---|---|
| [Support](../SUPPORT.md) | Where to get help and how to report a problem |

## Development

| Document | Purpose |
|---|---|
| [Contribution guide](../CONTRIBUTING.md) | Set up a development environment and open a pull request |
| [Tools index](../tools/README.md) | Local development and release scripts |
| [GitHub workflow](development/GITHUB_WORKFLOW.md) | Branches, pull requests, required checks, commits, dependencies, releases and rollback |
| [Source module map](../src/README.md) | Where implementation belongs and permitted dependencies |
| [Test suite map](../tests/README.md) | Which tests and evidence to use |
| [Scaling and extension checklist](development/SCALING_GUIDE.md) | Add features and games without unnecessary coupling |
| [Repository maintenance](development/REPOSITORY_MAINTENANCE.md) | Folder roles, documentation lifecycle and change controls |
| [Working with coding agents](development/AGENT_WORKFLOW.md) | Roles (D-002), rules that keep agents apart, the handover template |
| [Documentation plan](history/DOCUMENTATION_PLAN.md) | The 2026-12-02 inventory, findings and migration map behind this layout |

## Owner guides

| Document | Purpose |
|---|---|
| [Wukong smoke test](guides/SMOKE_TEST_WUKONG.md) | The first real-game check, with a backup and an undo path |
| [Stellar Blade smoke test](guides/SMOKE_TEST_STELLAR_BLADE.md) | Optional real-game check for the second adapter |

## History (kept as written; not updated)

| Document | Purpose |
|---|---|
| [Progress ledger](history/PROGRESS.md) | Phases 00–19: what each delivered, commands, CI results, PASS/HOLD |
| [Phase roadmap](CODEX_PHASES.md) | The original 00–19 phase prompts and acceptance gates |
| [Release audit](history/RELEASE_AUDIT.md) | Phase 19 gate-by-gate snapshot (HOLD); superseded by the [release checklist](stabilization/RELEASE_CHECKLIST.md) |

Screenshots in [`images/`](images) are rendered by CI from synthetic data. Every relative link in these documents is
checked in CI (`tools/dev/test-doc-links.ps1`).
