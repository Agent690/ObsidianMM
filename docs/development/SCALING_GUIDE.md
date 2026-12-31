# Scaling and extension checklist

ObsidianMM grows by extending its existing seven-project modular monolith. This is a contributor workflow and decision aid, not a new architecture, feature announcement or release approval. The [source module map](../../src/README.md), [architecture](../ARCHITECTURE.md) and [development blueprint](../DEVELOPMENT_BLUEPRINT.md) explain current boundaries and contracts. Keep the current scope and follow [AGENTS.md](../../AGENTS.md).

## Start a feature without creating unnecessary complexity

1. Identify one user outcome and the smallest measurable acceptance criteria. Read existing code and tests; do not duplicate the same capability, create a new project by default or move source files merely to make them look organized.
2. Select the responsible existing module. Domain logic and portable contracts stay in Core; use-case coordination in Application; game rules in Games; filesystem-changing operations in Deployment; persistence in Infrastructure; providers in Providers; WPF and composition in Desktop.
3. Specify expected unavailable, stale, cancellation and failure states. Preserve current safety rules and data. New I/O authority, plugin execution, remote access or security policy changes require a separate design and owner approval; do not add them through a convenience interface.
4. Add focused regression coverage first; then validate the full relevant suite, architecture rules, build and format. Record scope, exact evidence, exclusions and next gate in existing stabilization records.

## Where to extend safely

| Goal | Existing entry point | Required proof before declaring support |
|---|---|---|
| Add a game | Games bundled adapter registry, profile, classifier | Verify installation/build identity, actual supported package and save roots, capability flags, protected paths, fixture and owner-approved smoke evidence. Refuse unknown layouts. |
| Add compatibility or conflict detection | Existing Core rules and application queries | Exact scope and version association, stale or unknown data clearly labeled, bounded inputs, no file change from a report. Do not promise universal sorting. |
| Add installation or removal behavior | Existing Deployment coordinator and preview | Current verified plan, backup, ownership, journal, interruption/rollback tests and safe refusal; never bypass existing controls. |
| Add UI or profile workflow | Desktop composition, existing view models and Core ports | Accessibility, keyboard, layout, cancellation and stale state; reuse existing design patterns; UI does not write game files. |
| Add database field or migration | Infrastructure and Core models | Preserve user records, versioned migration and recovery, representative old and new synthetic data; no destructive fallback. |
| Add provider support | Providers and Core ports | Official API contract, consent, credentials/redaction, rate limits, offline errors, authorized mocked tests, policy/release checks. |

Read [game compatibility](../GAME_COMPATIBILITY.md) for current supported titles and actual evidence. The proposed capabilities of a future adapter are not proof of support.

## Keep growth measurable

- Measure first: cold startup, UI interaction, memory, archive/download throughput and large-library browsing where relevant. Compare like-for-like build, hardware and fixture sizes; use existing harness, never claim a synthetic benchmark is a general user result.
- Prefer bounded background work, cancellation, pagination and cache invalidation within existing boundaries. Introduce a new abstraction only when repeated use cases prove it is valuable. Avoid adding services, dependencies or database abstractions for hypothetical future scale.
- Use the architecture rules [tests](../../tests/ObsidianMM.Integration.Tests/ArchitectureTests.cs) as the boundary check. Match tests to the affected layer in the [test map](../../tests/README.md).
- Keep community extension proposals separate from existing bundled adapter support. Arbitrary plugin execution and unreviewed scripting are outside the current contract. An extensibility proposal must first define capabilities, isolation, permissions, versioning and safe failure; do not advertise it as implemented.

## Development at scale

Use one active writer per feature branch and a scoped reviewer. Before editing, record objective, exact starting ref, allowed paths, dependencies, acceptance and non-goals. Test, correct, review and verify before checkpointing. Keep private worktrees, model prompts, raw logs, game data and credentials outside public commits. Use the single [handover](../stabilization/HANDOVER.md), [decision record](../stabilization/DECISIONS.md), [bug tracker](../stabilization/BUG_TRACKER.md) and [test matrix](../stabilization/TEST_MATRIX.md) rather than duplicating them.

For GitHub branch and PR hygiene follow [GitHub workflow](GITHUB_WORKFLOW.md). Preserve unmatched or uncertain historical branches; deletion, repository security settings, push, merge and publication remain owner-controlled. The [release checklist](../stabilization/RELEASE_CHECKLIST.md) is independent of local code completion.
