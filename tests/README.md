# Tests and quality gates

Use the smallest relevant suite during development, then the repository's full acceptance process. A local focused pass is not a release decision. See the [test plan](../docs/TEST_PLAN.md) and [contributing guide](../CONTRIBUTING.md).

| Suite | What belongs here |
|---|---|
| [Core tests](ObsidianMM.Core.Tests/) | Pure rules and domain cases, deterministic boundary and error tests |
| [Desktop tests](ObsidianMM.Desktop.Tests/) | View-model state, navigation, composition and presentation contracts |
| [Integration tests](ObsidianMM.Integration.Tests/) | Synthetic storage, adapters, lifecycle, deployment, provider and architecture boundaries |

Start with [ArchitectureTests](ObsidianMM.Integration.Tests/ArchitectureTests.cs) for project reference changes. Keep WPF out of non-Desktop projects, package references out of Core, and versions centrally pinned. Do not weaken these rules to make a new feature compile.

Use Windows and the .NET SDK in [global.json](../global.json). From the repository root, after locked restore, the focused suite can be run with `dotnet test` on the appropriate project; the [full build procedure](../CONTRIBUTING.md#set-up) and [CI workflow](../.github/workflows/ci.yml) remain authoritative.

- Use generated temporary data only. Never run development tests against a player's game, saves, real library or credentials.
- Reproduce a defect before fixing it. Test refusal, cancellation, stale state, ordinary success and interrupted recovery where applicable.
- Keep test evidence tied to the exact commit. Report actual passes, failures, skips and excluded cases. A retry does not erase a failed run.
- Record meaningful results in [HANDOVER](../docs/stabilization/HANDOVER.md), [TEST_MATRIX](../docs/stabilization/TEST_MATRIX.md) and [BUG_TRACKER](../docs/stabilization/BUG_TRACKER.md); do not create competing status ledgers.
- Verify output and package acceptance separately using the [release checklist](../docs/stabilization/RELEASE_CHECKLIST.md). Real game validation requires separate owner authorization and backups.

[Source modules](../src/README.md) · [Scaling checklist](../docs/development/SCALING_GUIDE.md)
