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

A full SBOM and transitive license inventory are Phase 19 release gates.
