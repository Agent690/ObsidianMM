# Security policy

## Reporting a vulnerability

**[Open a private vulnerability report](https://github.com/Agent690/ObsidianMM/security/advisories/new)**

If private reporting is unavailable, contact the maintainer privately through GitHub. Keep vulnerability details out of public issues. For ordinary setup or installation questions, use [Support](SUPPORT.md).

| Include | Leave out |
|---|---|
| Build or commit, Windows version and affected operation | API keys, credentials and personal paths |
| Impact and conditions needed to reproduce it | Real saves, private logs and personal identifiers |
| Reproduction steps using a small synthetic fixture | Live game files and personal archives |

[Supported versions](#supported-versions) · [Scope](#scope) · [Current status](#current-status) · [Security design](#security-design)

## Supported versions

There is no stable release. Pre-releases (the first, `v0.1.0-prealpha-build.1`, on 2026-12-02) are for testing. Fixes go to `main`
and the next pre-release; older pre-releases are not updated.

## Scope

**In scope:** ObsidianMM's code, its installer and release packages, and the CI workflows that build them. For example: a crafted archive or `nxm://` link that writes outside the intended folder or runs code, a change to a game folder made without a preview and approval, a secret stored or logged in plain text, or a release artifact that can be swapped undetected.

**Out of scope:** the mods themselves, the games, the Nexus Mods service, and anything that needs an attacker who already runs code as the same Windows user (that is detected where possible, not prevented; see the [threat model](docs/THREAT_MODEL.md)). ObsidianMM must never be used to evade anti-cheat or to modify online multiplayer sessions.

## Current status

ObsidianMM is **pre-alpha**. It installs, enables, disables and removes mods through one journaled, backed-up deployment path, and it is being hardened in the stabilization track (S00–S11).

- **Self-review:** [SECURITY_AUDIT.md](docs/stabilization/SECURITY_AUDIT.md) maps each control below to its code and tests. Every bug and risk found so far is recorded in [BUG_TRACKER.md](docs/stabilization/BUG_TRACKER.md), with how it was confirmed and fixed.
- **Independent sign-off pending:** the stable release requires S11 approval on the candidate. See the [release checklist](docs/stabilization/RELEASE_CHECKLIST.md).
- **Not code-signed yet:** the public pre-alpha and regular CI test builds are unsigned. Verify downloaded files against the checksum list shipped with the same build.

## Security design

- **Network:** none by default. Nexus Mods access is opt-in. Framework release checks and downloads use GitHub when requested. No telemetry and no credential uploads; the provider's authorization and download rules are respected.
- **Untrusted input:** archive contents, mod metadata, `nxm://` links and game profiles are all untrusted. Paths are validated as Windows canonical paths; traversal, links and reparse points, alternate data streams, reserved names and case-insensitive collisions are refused. Extraction is streamed within size, memory and disk-space budgets.
- **Code:** installers and archive scripts are never run, and executable installers are blocked. Game-loaded frameworks (DLL or Lua) are a separate, high-risk capability: known layouts only, with explicit review and consent each time. A checksum alone never makes code safe.
- **Game and save folders:** least privilege, protected roots, a persistent transaction journal, verified backups, file ownership and drift detection. Nothing changes while the game is running or a file is locked, and files ObsidianMM doesn't manage are kept.
- **Secrets:** stored with Windows user-scoped protection (DPAPI); logs and exported reports are redacted. Tokens are never committed.
- **Releases:** security, failure-injection and Windows fixture tests must pass. Dependency notices, an SBOM and checksums come with every build, and artifacts are signed once a trusted signing key exists.
- **Updates:** ObsidianMM never updates itself, and won't without authenticated signatures and user approval.

The full policies (Obsidian Shield), scanner failure handling and release gates are in the [threat model](docs/THREAT_MODEL.md) and the [test plan](docs/TEST_PLAN.md).
