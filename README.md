<div align="center">

<img src="branding/obsidianmm-cyan-shard.png" width="72" alt="">

# ObsidianMM

**Manage mods for offline single-player games on Windows.**<br>
Preview file changes, switch profiles and back up saves on your PC.

[![CI](https://github.com/Agent690/ObsidianMM/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/Agent690/ObsidianMM/actions/workflows/ci.yml)
![Status: pre-alpha](https://img.shields.io/badge/status-pre--alpha-orange)
![Platform: Windows x64](https://img.shields.io/badge/platform-Windows%20x64-0078D4)
[![License: GPL-3.0-or-later](https://img.shields.io/badge/license-GPL--3.0--or--later-blue)](LICENSE)

**[Install for Windows](#install-the-windows-pre-alpha)** | [Quick start](docs/guides/QUICK_START.md) | [User handbook](docs/guides/README.md) | [Features](docs/FEATURES.md) | [Get help](SUPPORT.md)

</div>

> [!IMPORTANT]
> **Unsigned pre-alpha · for testing only.** The public download is build 1 from 2 December 2026. It predates the [unreleased fixes](CHANGELOG.md#unreleased). Back up your saves and existing mods separately before testing.

## Requirements and limitations

Windows 10 or 11 x64. Local use needs no account or administrator rights. Nexus Mods and requested framework downloads need internet access.

| Game | Mod support | Evidence |
|---|---|---|
| **Black Myth: Wukong** | PAK, IoStore, UE4SS and CSharpLoader | Owner reported working mods on Steam build `21393610`. Full smoke test pending. |
| **Stellar Blade** | PAK and IoStore | Tested with synthetic folders only. |

Other games remain unsupported. Check the [compatibility guide](docs/GAME_COMPATIBILITY.md) before selecting a game.

## Install the Windows pre-alpha

Choose a package from [pre-alpha build 1](https://github.com/Agent690/ObsidianMM/releases/tag/v0.1.0-prealpha-build.1). The release includes checksums, a software inventory and license notices.

| Package | When to use it |
|---|---|
| **[Setup EXE](https://github.com/Agent690/ObsidianMM/releases/download/v0.1.0-prealpha-build.1/ObsidianMM-Setup-x64.exe)** | Recommended for a per-user install with a Start menu shortcut |
| ZIP | Extract the app and run it without an installer |
| MSI | Use a per-user Windows Installer package for managed deployment |

1. Download the installer and `SHA256SUMS.txt` from the same GitHub release. Continue only if the installer hash matches the entry in the checksum file.
   ```powershell
   Get-FileHash .\ObsidianMM-Setup-x64.exe -Algorithm SHA256
   ```
2. Run the installer and open **ObsidianMM** from the Start menu. The public build is unsigned, so Windows SmartScreen may warn.
3. To uninstall, use **Windows Settings → Apps**. Your library, backups and settings stay in `%LOCALAPPDATA%\ObsidianMM`.

## Try a local mod

1. Close the game. In **Games**, scan Steam or Epic, or add a game folder. Select **Use this game**.
2. In **My Mods**, run **Game verification**. Installation stays in preview until the check passes for this build.
3. Choose **Check a mod archive…** and select a ZIP, 7z or RAR file. Review the proposed paths and conflicts before approving **Safe Install**.

[Installation walkthrough](docs/guides/USER_GUIDE.md#4-check-and-install-a-mod) | [Practical use cases](docs/guides/USE_CASES.md) | [Troubleshooting](docs/guides/TROUBLESHOOTING.md)

## Screenshots

These public-source screenshots use synthetic test data; the older downloadable build may look different. Select an image to open it at full size.

<table>
<tr>
<td width="50%"><a href="docs/images/games.png"><img src="docs/images/games.png" alt="Games screen with synthetic data" width="440"></a><br><strong>Games</strong> · Choose a detected installation</td>
<td width="50%"><a href="docs/images/profiles.png"><img src="docs/images/profiles.png" alt="Profiles screen with synthetic data" width="440"></a><br><strong>Profiles</strong> · Switch between mod sets</td>
</tr>
<tr>
<td width="50%"><a href="docs/images/frameworks.png"><img src="docs/images/frameworks.png" alt="Frameworks screen with synthetic data" width="440"></a><br><strong>Frameworks</strong> · Review framework status</td>
<td width="50%"><a href="docs/images/settings-themes.png"><img src="docs/images/settings-themes.png" alt="Appearance screen with synthetic data" width="440"></a><br><strong>Appearance</strong> · Choose a theme</td>
</tr>
</table>

<details>
<summary>Keyboard navigation and command palette</summary>

Press <kbd>Ctrl</kbd> + <kbd>K</kbd> to jump to a page.

![Command palette with navigation shortcuts](docs/images/command-palette.png)

</details>

## What it does

| Task | Where to start |
|---|---|
| Enable, disable, repair or undo mod changes | [My Mods](docs/guides/USER_GUIDE.md#5-manage-installed-mods) |
| Switch mod sets or return to Vanilla Mode | [Profiles](docs/guides/USER_GUIDE.md#7-profiles) |
| Download mods and check for updates with a personal API key | [Nexus Mods](docs/guides/USER_GUIDE.md#8-nexus-mods-and-downloads) |
| Protect game progress | [Save backups](docs/guides/USER_GUIDE.md#10-save-backups) |
| Check file health with Mod Doctor or export a report | [Diagnostics](docs/guides/USER_GUIDE.md#11-diagnostics) |

## Safety principles

- **Local storage.** No telemetry or cloud account. Nexus access is optional. Framework release checks and downloads contact GitHub on request.
- **File changes.** Deployment uses previews, a transaction journal and backups. Keep your own copies of saves and mods.
- **Code mods.** Frameworks require a recognized layout, a folder check and explicit consent. A game can load executable code from a mod. Review the source before approving it.
- **Archive limits.** The low-integrity extraction worker has process and memory limits but can still read user-accessible files and use the network. Defender is the supported scanner. See the [security audit](docs/stabilization/SECURITY_AUDIT.md).
- **Offline play only.** No online cheating or anti-cheat bypasses.

## Project status

**Stable release on hold.** Production signing, final hardware checks, consumer Windows validation and independent review remain open. The app has no automatic updates. Nexus registration is pending and provider tests use simulated responses.

[Build and test evidence](docs/stabilization/CURRENT_STATUS.md) · [Release checklist](docs/stabilization/RELEASE_CHECKLIST.md) · [Changelog](CHANGELOG.md)

## Build from source

Windows x64 contributors need the [.NET 10 SDK version pinned here](global.json). See [development setup](CONTRIBUTING.md#set-up) for the complete build and test commands.

<details>
<summary>Repository layout and development builds</summary>

## Repository layout

| Path | Contents |
|---|---|
| [`src/`](src/) | Seven .NET projects, including the WPF desktop app, deployment engine, and provider integrations |
| [`tests/`](tests/) | Core, Desktop, and Integration tests |
| [`docs/`](docs/) | User guides, architecture, release policy, and stabilization evidence |
| [`installer/`](installer/) | Inno Setup and WiX installer source |
| [`branding/`](branding/) | App artwork and branding history |
| [`tools/`](tools/) | Developer setup, documentation checks, and release tooling |
| [`.github/`](.github/) | GitHub Actions, contribution templates, and repository automation |

The [architecture guide](docs/ARCHITECTURE.md) covers project boundaries and recipes for extending the app. For developers: [source modules](src/README.md), [test suites](tests/README.md), and [scaling and extension checklist](docs/development/SCALING_GUIDE.md).

Newer commits can be tested through [GitHub Actions](https://github.com/Agent690/ObsidianMM/actions/workflows/ci.yml). Sign in, open a successful run for the commit you want, and download the **ObsidianMM** artifact while it is available. These artifacts are CI test builds.

</details>

## Documentation

[Documentation index](docs/README.md) | [User handbook](docs/guides/README.md) | [Feature availability](docs/FEATURES.md) | [Repository maintenance](docs/development/REPOSITORY_MAINTENANCE.md) | [Architecture](docs/ARCHITECTURE.md) | [Design system](docs/DESIGN_SYSTEM.md) | [Threat model](docs/THREAT_MODEL.md) | [Release policy](docs/RELEASE.md)

## Contributing and security

[Get support](SUPPORT.md) · [Contribute](CONTRIBUTING.md) · [Report a vulnerability privately](SECURITY.md#reporting-a-vulnerability) · [Agent instructions](AGENTS.md)

## License

ObsidianMM is free software under [GPL-3.0-or-later](LICENSE). Third-party notices are in [NOTICE.md](NOTICE.md).

[UE MM](https://github.com/KintaroModding/uemodmanager) was an architectural reference only: no affiliation and no reused code. ObsidianMM is not affiliated with or endorsed by Nexus Mods or any game publisher.
