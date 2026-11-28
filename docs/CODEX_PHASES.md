# V3.3 Codex prompts — 20 phases

Prepend to each: Read AGENTS.md and all V3.3 docs; inspect actual repo and prior gate. Work on one feature branch, one phase only. Use synthetic fixtures, no live games/credentials without explicit approval. Implement mandatory security alongside functionality; no fake endpoints, test results or placeholders presented as working. Run actual Windows commands, fix failures, record evidence and PASS/HOLD in PROGRESS.md. Stop and submit PR; never merge or release without owner approval. Apply TEST_PLAN.md relevant gates.

## Phase 00 — Planning
Implement: Review V3.3 docs, scope, license, threats and PR; owner merge required.
Gate: demonstrate all listed behavior with relevant TEST_PLAN evidence; otherwise HOLD. No next phase until review.

## Phase 01 — Foundation
Implement: Pin .NET SDK/packages; WPF modular solution, Windows CI, locked restore/build/test and startup.
Gate: demonstrate all listed behavior with relevant TEST_PLAN evidence; otherwise HOLD. No next phase until review.

## Phase 02 — UI shell
Implement: Ten pages, shared controls, accessibility, honest empty states, command palette and task UI.
Gate: demonstrate all listed behavior with relevant TEST_PLAN evidence; otherwise HOLD. No next phase until review.

## Phase 03 — Themes
Implement: Seven palettes, live preview/persistence, reduced effects, DPI and contrast evidence.
Gate: demonstrate all listed behavior with relevant TEST_PLAN evidence; otherwise HOLD. No next phase until review.

## Phase 04 — Storage
Implement: SQLite migrations, immutable library, ACLs, DPAPI, queue schema and recovery tests.
Gate: demonstrate all listed behavior with relevant TEST_PLAN evidence; otherwise HOLD. No next phase until review.

## Phase 05 — Detection
Implement: Steam/Epic/manual verified roots, moved/missing/ambiguous fixtures.
Gate: demonstrate all listed behavior with relevant TEST_PLAN evidence; otherwise HOLD. No next phase until review.

## Phase 06 — Archives
Implement: Bounded ZIP/7z/RAR staging, path/identity tests, malware screening and cancellation.
Gate: demonstrate all listed behavior with relevant TEST_PLAN evidence; otherwise HOLD. No next phase until review.

## Phase 07 — Deployment
Implement: Coordinator, ownership, journal, backups, locks, failure injection and restart reconciliation.
Gate: demonstrate all listed behavior with relevant TEST_PLAN evidence; otherwise HOLD. No next phase until review.

## Phase 08 — Classification
Implement: Adapter rules, matching, variants, dependency and conflict checks; unknowns stop.
Gate: demonstrate all listed behavior with relevant TEST_PLAN evidence; otherwise HOLD. No next phase until review.

## Phase 09 — Installation
Implement: Safe/Smart Auto/Manual policy, exact plan approval, dry run, scanner and risk gates.
Gate: demonstrate all listed behavior with relevant TEST_PLAN evidence; otherwise HOLD. No next phase until review.

## Phase 10 — Lifecycle
Implement: Enable/disable/uninstall/reinstall/repair/bulk/undo/managed vanilla; verify shared ownership.
Gate: demonstrate all listed behavior with relevant TEST_PLAN evidence; otherwise HOLD. No next phase until review.

## Phase 11 — Wukong
Implement: First PAK adapter and full local workflow; fixture then owner-approved real-game smoke.
Gate: demonstrate all listed behavior with relevant TEST_PLAN evidence; otherwise HOLD. No next phase until review.

## Phase 12 — Nexus
Implement: Verify current official API/AUP, auth/DPAPI, NXM, quotas, cache and browser fallback; mock HTTP.
Gate: demonstrate all listed behavior with relevant TEST_PLAN evidence; otherwise HOLD. No next phase until review.

## Phase 13 — Downloads
Implement: Persistent bounded queue, validated resume, watcher reconciliation and deduplication.
Gate: demonstrate all listed behavior with relevant TEST_PLAN evidence; otherwise HOLD. No next phase until review.

## Phase 14 — Updates
Implement: Per-file versions, pins, opt-in checks, compatibility invalidation, approved rollback.
Gate: demonstrate all listed behavior with relevant TEST_PLAN evidence; otherwise HOLD. No next phase until review.

## Phase 15 — Frameworks
Implement: Verified UE4SS/CSharpLoader/IoStore only where supported; high-risk consent and rollback.
Gate: demonstrate all listed behavior with relevant TEST_PLAN evidence; otherwise HOLD. No next phase until review.

## Phase 16 — Profiles
Implement: Dependency cycles, profile switching, test profiles, metadata export/import, Last Known Good.
Gate: demonstrate all listed behavior with relevant TEST_PLAN evidence; otherwise HOLD. No next phase until review.

## Phase 17 — Diagnostics
Implement: Mod Doctor, save snapshots, restore, storage manager, redacted logs and pre-launch checks.
Gate: demonstrate all listed behavior with relevant TEST_PLAN evidence; otherwise HOLD. No next phase until review.

## Phase 18 — Expansion optional
Implement: One verified adapter at a time; regression and authorized smoke tests.
Gate: demonstrate all listed behavior with relevant TEST_PLAN evidence; otherwise HOLD. No next phase until review.

## Phase 19 — Release
Implement: Audit all gates, Windows QA, signing/unsigned policy, SBOM, licenses, Nexus registration and owner approval.
Gate: demonstrate all listed behavior with relevant TEST_PLAN evidence; otherwise HOLD. No next phase until review.

Report: branch/commit, changed paths, commands, actual counts, screenshots where relevant, limitations, risks, PASS/HOLD.
