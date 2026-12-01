# Security policy

## Scope and status
ObsidianMM is intended for supported offline single-player game modding. It is **pre-alpha** and unreleased. It can install, enable, disable and remove mods through one journaled, backed-up deployment path, and it is being hardened in the stabilization track (S00–S11). Do not use ObsidianMM to evade anti-cheat or modify online multiplayer sessions.

- **What is in place, and the known gaps:** the S00 security self-review, [docs/stabilization/SECURITY_AUDIT.md](docs/stabilization/SECURITY_AUDIT.md), maps each control below to its code and tests. Open findings (no Critical or High) are in [BUG_TRACKER.md](docs/stabilization/BUG_TRACKER.md).
- **Not independently reviewed yet:** that review was written by the same assistant that wrote much of the code. An independent audit (S11) is required before any public release.

## Supported versions
No release has been published. Only the `main` branch is supported.

## Required controls
- Default to no network activity; explicit Nexus or other provider actions may use HTTPS. No telemetry or credential uploads. Respect the provider's authorization and download restrictions.
- Treat all archive contents, mod metadata, NXM links and game profiles as untrusted. Validate Windows canonical paths, reject traversal, links/reparse points, alternate data streams, reserved names and case-insensitive collisions. Enforce streamed extraction budgets and disk-space limits.
- Do not execute installers or archive scripts. Block executable installers and unsupported file types. Supported game-loaded DLL/Lua frameworks are separate high-risk capabilities requiring explicit review, provenance and consent; a checksum cannot establish safety.
- Use least privilege, protected game/save roots, persistent transaction journals, verified backups, file ownership and drift detection. Stop if the game is running or a file is locked. Preserve unmanaged files.
- Store secrets with Windows user-scoped protection; redact logs and exported reports. Never commit tokens.
- Security, failure-injection and Windows fixture tests must pass before a release. Publish dependency notices, SBOM and checksums; sign release artifacts when a trusted signing key exists.

## Reporting a vulnerability
Use **Security → Report a vulnerability** (private vulnerability reporting) on GitHub. If that is unavailable, contact the maintainer privately. Do not open a public issue with exploit details, credentials or personal paths.

## V3.3 normative extension
See [docs/THREAT_MODEL.md](docs/THREAT_MODEL.md) and [docs/TEST_PLAN.md](docs/TEST_PLAN.md) for mandatory Obsidian Shield policies, scanner failure handling, security profiles and release gates; SECURITY_AUDIT.md records which are implemented. ObsidianMM has no automatic updates, and won't get any without authenticated signatures and user approval.
