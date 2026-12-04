# Obsidian Shield — threat model V3.3

The requirements below are V3.3 as approved, one sentence per line with the words unchanged (reflowed on 2026-12-02 from one paragraph per section). What is and isn't implemented is listed after them, with evidence.

## Assets, boundaries and limits

- Assets: game originals, saves, archives, credentials, profiles, journal, backups, release signing trust.
- Boundaries: untrusted archives/metadata/NXM/HTTP, local external tools, filesystem races, UI-to-coordinator, provider and update supply chain.
- Same-user malware and game-loaded code cannot be fully contained; staging is not a sandbox.
- No guarantee of malware-free mods.

## Mandatory controls

- Mandatory: standard user, private ACL staging, no auto-execution, canonical path and handle identity checks at mutation, reject links/reparse/hardlink risks/ADS/device names/case and Unicode aliases, bounded streamed extraction (default 2 GiB expanded, bounded override), entries/time/disk/nesting limits, no overwrites in staging.
- Consider restricted parser worker; document residual risk if unavailable.
- Protect original/unmanaged files, saves, executables; per-install lock, process checks, durable intent/preimages, verified rollback and startup reconciliation.
- External game launch race cannot be eliminated; stop/recover when detected.
- Never disable antivirus or add exclusions.

## Scanning, code and security profiles

- Use Defender where available; optional ClamAV/YARA or opt-in hash reputation only, no file upload.
- Distinguish no threats detected, threat detected, unavailable, failed, not checked.
- Detected malware blocks; unavailable/failed blocks Smart Auto and Maximum Security, Balanced/Advanced require explicit review where policy permits.
- DLL/Lua/framework code high risk, separate adapter capability/provenance/consent, never auto-install; Maximum Security blocks.
- Hash/signature do not establish safety.
- Mandatory controls immutable across modes.
- Balanced default; Advanced adds configuration only.

## Network, secrets, updates and supply chain

- HTTPS/TLS validation, approved provider endpoints, strict NXM parsing, no credential forwarding on redirects, DPAPI user scope, redact logs and signed URLs, revoke/logout.
- Sanitize descriptions/links; bound image decoding; treat remote text as data.
- Validate profile imports and bundled reviewed adapter schemas.
- No arbitrary plugins.
- No telemetry.
- Authenticated update manifest and trusted signatures, anti-downgrade policy, user approval; if signing unavailable disclose unsigned and disable automatic update.
- Pin dependencies, secret scan, vulnerability scan, SBOM, license review.
- Security logs local, bounded, redacted, not tamper-proof.
- Backup hashes detect corruption but same-user tampering remains possible.
- Emergency lockdown blocks mutations on unresolved recovery.
- Report vulnerabilities privately.

## Implementation status

From the code and tests on 2026-12-02. Details and test names are in
[stabilization/SECURITY_AUDIT.md](stabilization/SECURITY_AUDIT.md); open items in
[stabilization/BUG_TRACKER.md](stabilization/BUG_TRACKER.md).

| Requirement | Status | Where |
|---|---|---|
| Standard user, no administrator rights | implemented | `app.manifest` (`asInvoker`) |
| Private ACL staging, no auto-execution | implemented | `PrivateDirectory`, `ArchiveStager` |
| Path checks at mutation; links, reparse points, hardlinks, ADS, device names, case and Unicode aliases refused | implemented | `ArchivePathRules`, `SafeFiles`, `SafeFiles.HoldFolders` (S01) |
| Bounded streamed extraction: 2 GiB total by default, 20,000 entries, 15 minutes, a free-space margin | implemented | `ArchiveLimits` in `Core/Archives/ArchiveModels.cs` (S03) |
| Nested archives | not extracted: an archive inside an archive is an unknown file, so the classifier stops | `UnrealPackageClassifier` |
| Restricted parser worker | **implemented, without AppContainer** (PR #116): parsing runs in a separate worker process that the app can stop (CQA-01, CQA-04), at low integrity (writes only into its staging folder) and in a job object (no child processes, 1 GB cap, no clipboard; ends with the app). Residual risk: a decoder flaw can read the user's files and use the network | `Platform/ArchiveWorker.cs`, `Platform/WorkerSandbox.cs` |
| Per-install lock, game-running check, journal with preimages, verified rollback, startup reconciliation, lockdown on unresolved recovery | implemented | `DeploymentCoordinator` (`Execute`, `Recover`, `EnsureNotBlocked`) |
| Never disable antivirus or add exclusions | implemented (no such code) | — |
| Defender scan; the five scan states | implemented | `ScanVerdict` (no threats detected, threat detected, unavailable, failed, not checked) |
| ClamAV, YARA, hash reputation (optional) | **not implemented** | — |
| DLL/Lua/framework code: separate consent, never auto-installed, blocked by Maximum Security | implemented for UE4SS and CSharpLoader layouts | `FrameworkLayouts`, `InstallPolicy` |
| HTTPS, allowlisted hosts, strict NXM parsing, no credentials on redirects | implemented | `SafeDownloader`, `NxmLink` |
| DPAPI user scope, redacted logs and links, disconnect | implemented | `DpapiSecretStore`, `FileAppLog`, `NexusService.Disconnect` |
| Sanitized descriptions and links; bounded image decoding | not applicable yet: no mod descriptions or images are shown | — |
| Validated profile imports; bundled reviewed adapters only; no plugins; no telemetry | implemented | `ProfileTransfer`, `GameProfiles` |
| Authenticated updates | no automatic updates exist; builds are marked unsigned | [RELEASE.md](RELEASE.md) |
| Pinned dependencies, secret scan, vulnerability scan, SBOM, license review | implemented in CI | `release-build.yml`, `Directory.Packages.props`, [NOTICE.md](../NOTICE.md) |
| Signed releases | **not yet**: no certificate (MISS-003) | [RELEASE.md](RELEASE.md) |
