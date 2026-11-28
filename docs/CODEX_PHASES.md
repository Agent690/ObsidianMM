# ObsidianMM — phase-by-phase Codex prompts

Use one prompt at a time in the Agent690/ObsidianMM checkout. Read AGENTS.md and DEVELOPMENT_BLUEPRINT.md; keep main untouched. Never treat this checklist as evidence of success.

## Master instruction (prepend to every phase)
Inspect git status, existing architecture, open issues and docs/PROGRESS.md. State intended changes and dependencies. Use a dedicated feature branch based on the reviewed previous phase. Implement only current scope, including realistic error handling and tests. Use synthetic temp-directory fixtures; do not touch live games or credentials. Follow the approved Obsidian Glass UI and security design. No placeholders presented as working features, no unapproved dependencies, no fake results. Run available exact commands, capture results and limitations, update progress ledger with PASS or HOLD. Stop after the phase; submit a reviewable PR and do not merge/publish without owner approval.

## Phase 00 — Repository planning
Review the documentation PR. Confirm C#/.NET 10 WPF, GPL-3.0-or-later, initial Wukong target, local-first networking and UI reference. Check license and attribution, stale README links and build script. Gate: owner review and merge of planning PR, no fake implementation claims.

## Phase 01 — Foundation and Windows CI
Create solution and minimal projects described in blueprint (defer unused modules until needed), central package versions, SDK pin, nullable, analyzers, lockfiles, .gitignore, Windows CI restore/build/test. Minimal WPF startup and core unit test. Add deterministic build scripts with error propagation; no distribution yet. Gate: fresh Windows checkout restores/builds/tests and UI launches; workflow results actually observed.

## Phase 02 — Design system and shell
Implement resource dictionaries, semantic colors, reusable cards/buttons/tables/dialogs and navigation from DESIGN_SYSTEM.md. Add reduced-effects, scalable layouts and keyboard accessibility. Show synthetic demo state only when explicitly labeled; real data starts empty. Gate: screenshots at required sizes/scales, focus/contrast review, no clipped controls, no unnecessary idle animation. No filesystem writes.

## Phase 03 — Storage and game detection
Implement SQLite schema/migrations, data directories, DPAPI secret abstraction (no real secret), game profile schema and Steam/Epic/manual detection via read-only fixtures. Validate roots, executable and game capabilities. Gate: schema migration/rollback, invalid root and ambiguous discovery tests, no network or real game mutation.

## Phase 04 — Secure archive import
Implement private staging, ZIP then tested 7z/RAR adapters, immutable archive storage and SHA-256. Strict Windows path and reparse validation, streamed budgets, cancellation, unsupported type rejection, archive variants and safe cleanup. Gate: traversal/absolute/UNC/ADS/device/case collisions, links, oversized archive, incomplete bundle and disk failure tests; no outside writes and no execution.

## Phase 05 — Deployment and crash recovery
Implement plans, preview model, per-install locks, game process checks, managed file ownership, durable preimage/journal, verified deployment and rollback. Refuse unmanaged collisions, external drift and locked files. Inject failures before/after each journal/DB/filesystem step, simulate restart and retry. Gate: fixture returns to old state or reports explicit blocked recovery; never loses originals, no false success.

## Phase 06 — Wukong first vertical slice
Implement independently validated game adapter for a known build and PAK layout. Connect real local import, preview, deploy, enable/disable, uninstall, verify and launch UI. No framework code yet; hide unsupported features. Gate: complete fixture workflow and owner-approved manual test on specified offline game/store build with backup; record compatibility, no anti-cheat bypass.

## Phase 07 — Nexus metadata and authorization
Read current official Nexus API docs/AUP before coding; record contracts and policy. Implement opt-in provider, DPAPI key, user-initiated metadata requests, cache, logout, rate-limit handling, open page/browser fallback, validated NXM parser. Mock HTTP; no fabricated endpoints and no token logs. Gate: offline/auth/revocation/429/malformed URI tests; owner-controlled live test optional; public registration outstanding must be recorded.

## Phase 08 — Authorized downloads and updates
Implement persisted download queue, cancellation, resume with validated range/ETag, verified completed content, per-file version checks, staged user-confirmed updates and rollback. Respect free/Premium entitlements and signed URLs; never bypass provider rules. Gate: mocked interruption, stale ETag, size mismatch, redirect, missing file, disk full, update rollback and no install of partial files.

## Phase 09 — Framework and advanced UE support
Add game-specific UE4SS/C# Loader, Blueprint/IoStore only where documented and tested. Separate explicit high-risk approval, pinned provenance/hash, version compatibility, backup, unmanaged loader refusal and dependency warnings. No runtime injection tooling or bypasses developed by manager. Gate: fixtures for loader conflicts, version mismatch, shared libs and rollback; owner-approved real-game verification or feature remains unavailable.

## Phase 10 — Profiles, conflicts, mod organization
Implement atomic profile switching through deployment coordinator, dependency DAG with cycles/missing versions, exact file collision/shared file handling, profile export metadata (not mod archives), tags/search and adapter-supported ordering only. Gate: A->B->A hash consistency, interrupted switch recovery, missing dependency and external drift tests. No claim to detect all internal assets.

## Phase 11 — Backups, configuration, diagnostics
Implement verified save snapshot/restore, retention/pinning, configuration editor limited to adapter-approved text files with validation/preimage, local logs and privacy-redacted report export. Gate: restore with pre-restore snapshot, corrupt archive, active game, sensitive log redaction, invalid config and disk failure tests.

## Phase 12 — Expansion (optional)
Only after previous gates, add one independently verified title/engine at a time. Consider RE Engine, other Unreal titles or OpenMods provider; document supported builds and per-adapter capabilities. Gate: new adapter fixture suite plus authorized real-game smoke tests; existing Wukong regression suite remains green. No blanket engine support claim.

## Phase 13 — Release hardening
Audit threat model, all data-loss paths, dependency licenses/versions, security scans, CI, Windows accessibility/performance and clean install/uninstall. Package x64 with documented .NET runtime strategy, SBOM, full notices and checksums; sign if available or disclose unsigned, disable auto-update without signature verification. If public Nexus usage, require registration confirmation. Gate: no unresolved critical/high findings, actual CI/build outputs and manual QA evidence, owner approval before tag or release.

## Completion report template
Phase / branch / commit; scope; changed files; commands and actual pass/fail/skip counts; fixture/real device distinctions; screenshots if relevant; risks and blockers; PASS/HOLD; next phase (not started).
