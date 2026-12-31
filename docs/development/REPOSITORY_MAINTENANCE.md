# Repository maintenance and documentation organization

Use the existing seven-project modular architecture rather than creating new top-level components by default. This is a documentation and contributor workflow, not a new product feature announcement. Source and test directory moves require a behavior-preserving plan and verification.

| Location | Contents |
|---|---|
| Root README, CONTRIBUTING, SUPPORT, SECURITY | Project entry, setup, appropriate support and reporting |
| [User handbook](../guides/README.md) | Quick start, use cases, user guide and troubleshooting |
| [Features](../FEATURES.md) and [game compatibility](../GAME_COMPATIBILITY.md) | Accurate capabilities and limits |
| [Scaling checklist](SCALING_GUIDE.md) and [GitHub workflow](GITHUB_WORKFLOW.md) | Contributor guidance and branch hygiene |
| [Architecture](../ARCHITECTURE.md), [design system](../DESIGN_SYSTEM.md), [threat model](../THREAT_MODEL.md) | System explanations and contracts |
| [Current release evidence](../stabilization/CURRENT_STATUS.md) | Verified snapshots, release gates, handover and tests |
| [History](../history/PROGRESS.md) | Dated preserved evidence, not current claims |
| [Source](../../src/README.md), [tests](../../tests/README.md) | Module and regression suite maps |
| [Tools](../../tools/README.md), [installer](../../installer), [branding](../../branding), [CI](../../.github) | Development and release infrastructure |

## Keep the project maintainable

- One writer per scoped task; use an isolated branch and preserve the current source and test boundaries. Do not move files solely to reduce folder count.
- Reuse existing contracts; only introduce new dependencies, layers or refactors when evidence demonstrates a need. Review behavior-changing work separately.
- Keep current user instructions distinct from source-only capabilities, planned features and dated release evidence. Never call a feature released solely because a commit exists.
- Keep private logs, keys, machine-specific data and unpublished implementation evidence out of public commits. Review branches before any deletion; no automatic cleanup of unknown work. Keep unfinished application work local. Only verified, expressly approved code or documentation changes may be published.
- Before merging a documentation change, run `pwsh tools/dev/test-doc-links.ps1`, review heading anchors and actual source/UI claims, and inspect the changed-path list. The relative-link tool does not prove real-game behavior or external URL availability. For code changes, follow the separate test and release gates.

[Documentation index](../README.md)
