# Notices
Copyright (C) 2026 Agent690 / ObsidianMM Contributors.

ObsidianMM is licensed under GPL version 3 or, at your option, any later version, preserving the original repository grant. See LICENSE for the full GPLv3 text.

Technical reference: UE MM by KintaroModding and contributors, https://github.com/KintaroModding/uemodmanager. This planning change does not reuse upstream application code. If code/assets are reused later, review GPL compatibility, provenance, copyright and the upstream NOTICE.md additional terms before incorporating them; preserve required attribution and mark derivative versions distinctly. Do not imply endorsement by Nexus Mods or game publishers. Game artwork and logos require appropriate rights; use local user-selected or licensed artwork.

## Third-party packages
Pinned in Directory.Packages.props. Licenses below are compatible with GPL-3.0-or-later distribution.

| Package | Version | License | Use |
|---|---|---|---|
| CommunityToolkit.Mvvm | 8.4.2 | MIT | Desktop view models (shipped) |
| Microsoft.Extensions.DependencyInjection | 10.0.0 | MIT | Desktop composition root (shipped) |
| Microsoft.Data.Sqlite | 10.0.11 | MIT | Local database (shipped; bundles the public-domain SQLite library via SQLitePCLRaw, Apache-2.0) |
| System.Security.Cryptography.ProtectedData | 10.0.10 | MIT | Windows DPAPI secret protection (shipped) |
| SharpCompress | 0.50.11 | MIT (includes Bouncy Castle MIT-style notice; 7-Zip/LZMA, XZ and Zstandard ports credited upstream) | Reading ZIP, 7z and RAR mod archives (shipped; read-only use) |
| Microsoft.NET.Test.Sdk | 17.14.1 | MIT | Tests only (not shipped) |
| xunit | 2.9.3 | Apache-2.0 | Tests only (not shipped) |
| xunit.runner.visualstudio | 3.1.4 | Apache-2.0 | Tests only (not shipped) |

Release packages also ship these transitive components, all checked by `tools/release/release-inventory.ps1` against an allow-list:

| Component | Version | License | Use |
|---|---|---|---|
| Microsoft.Data.Sqlite.Core | 10.0.11 | MIT | SQLite ADO.NET provider (shipped) |
| Microsoft.Extensions.DependencyInjection.Abstractions | 10.0.0 | MIT | Dependency injection contracts (shipped) |
| SQLitePCLRaw.core, .provider.e_sqlite3, .lib.e_sqlite3, .bundle_e_sqlite3 | 2.1.12 | Apache-2.0 | Native SQLite binding; SQLite itself is public domain (shipped) |
| .NET runtime and Windows Desktop runtime packs (win-x64) | 10.0.x | MIT | Self-contained runtime (shipped in release zips) |

Each release zip carries the generated `THIRD-PARTY-NOTICES.md` and a CycloneDX SBOM (`ObsidianMM.sbom.cdx.json`) listing exactly what it contains. See docs/RELEASE.md.

## Installer
The setup program (`ObsidianMM-Setup-*.exe`) is built with Inno Setup 6 (version 6.7.4, pinned; DECISIONS D-020) by Jordan Russell and Martijn Laan (https://jrsoftware.org/isinfo.php), whose licence allows free use and distribution of installers made with it. Inno Setup is a build tool and is not part of ObsidianMM itself; the installer's own code runs only while installing or uninstalling.

The optional MSI is built with the WiX Toolset 5.0.2 (https://wixtoolset.org), licensed MS-RL. WiX is a build tool; the MSI contains ObsidianMM's files and standard Windows Installer tables, and no WiX code runs on the user's PC.

The application icon is an original placeholder made for this project (`branding/`); it will be replaced by the approved logo.
