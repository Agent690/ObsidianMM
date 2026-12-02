# Smart Mod Engine V3.3

The requirements below are V3.3 as approved, one sentence per line with the words unchanged (reflowed on 2026-12-02 from one paragraph per section). What is and isn't implemented is listed after them, with evidence.

## Detection and download folders

- Detect Steam/Epic supported manifests or validated manual paths; targeted scans only.
- Watch user-selected download folders with debounce, bounded reconciliation after overflow, stability checks and immutable copy/hash; partial downloads never install.
- FileSystemWatcher is a hint, not completion proof.
- Match Nexus game/mod/file IDs, verified metadata or recorded hashes; filenames are candidates only.
- Never infer installed status from provider history.
- Scan existing unmanaged mods read-only; adoption requires explicit ownership review and never deletes originals.

## Classification and dependencies

- Classify using adapter rules, file signatures, structure, complete IoStore groups and known variants; unknown layouts stop.
- Dependency graph checks missing versions, cycles, known incompatibility and exact-path collisions; internal asset conflicts may remain unknown.
- Resolve only verified choices; no arbitrary scripts.

## Install modes

- Safe Install default: stage, validate, screen, classify, plan, preview, confirm.
- Smart Auto default off: scoped revocable rule for game/install/package class, no executable content, no unknown compatibility, no unresolved conflict, successful current scan and known dependencies; approval bound to exact plan hash, package hash, game build and policy revision.
- Revalidate immediately before mutation.
- Advanced Manual selects permitted variants/paths only.
- Maximum Security disables Smart Auto and executable mods.

## Operations, queue and profiles

- All install/enable/disable/uninstall/update/repair/profile switch/undo operations use the coordinator and durable recovery.
- Disable retains registration and archive; uninstall removes registration/deployment but retains archive; permanent deletion separately confirmed and reference-safe.
- Shared identical files retain owners; unmanaged collisions block.
- Vanilla Mode disables managed mods only.
- Repair drift requires review, not silent overwrite.
- Bulk operations use explicit dependency-aware plans and report partial results.
- Pin versions; updates checked with opt-in, applied with approval.
- Persistent queue states pending/running/waiting/failed/cancelled/completed/recovery-blocked; idempotency, bounded retries, cancellation and restart reconciliation.
- Last Known Good user-confirmed, restore only verified retained content.
- Export versioned profile metadata, not archives; imported manifests schema-validated, no executable instructions.

## Implementation status

From the code and tests on 2026-12-02.

| Requirement | Status | Where |
|---|---|---|
| Steam and Epic detection, validated manual paths | implemented | `SteamDetector`, `EpicDetector`, `InstallValidator` |
| Watched download folders: debounce, overflow reconciliation, stability, copy and hash | implemented | `DownloadFolderWatcher` |
| Matching by Nexus ids and recorded hashes | implemented | `ProviderLinks`, `NexusService` (MD5 check, S04) |
| Scanning existing unmanaged mods, and adopting them | **not implemented**. Unmanaged files are only protected: never overwritten or deleted | — |
| Classification by adapter rules; unknown layouts stop; complete IoStore sets | implemented | `UnrealPackageClassifier` |
| Dependencies: missing versions, cycles, known incompatibility, exact-path conflicts | implemented | `ModLifecycleService.Dependencies`, `ConflictScanner` |
| Safe Install (default), Smart Auto (off by default, scoped rules bound to the exact plan), Advanced Manual, Maximum Security | implemented | `InstallPolicy`, `AutomationRules` table |
| Every operation through the coordinator with durable recovery | implemented | `DeploymentCoordinator` |
| Disable, uninstall, permanent delete, shared owners, Vanilla Mode, repair with review | implemented | `ModLifecycleService`; permanent deletion of unused archives after review: `StorageManager.RemoveUnusedAsync` |
| Bulk operations report partial results | implemented (S06: "N of M changed", not attempted, needs review) | `LifecycleTests` |
| Version pins, opt-in update checks applied with approval | implemented | `NexusUpdateChecker` |
| Persistent queue with all seven states, bounded retries, restart reconciliation | implemented | `NexusDownloadQueue`, `TaskJobs` |
| Last Known Good, profile export and import | implemented | `ModLifecycleService.Profiles`, `ProfileTransfer` |
