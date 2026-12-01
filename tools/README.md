# Tools

PowerShell scripts for developers and for CI. All are linted by PSScriptAnalyzer in CI. None of them touch a game folder.

## `dev/`: for developers

| Script | What it does |
|---|---|
| `setup-dev.ps1` | Installs the development tools with winget. Run through `setup-dev.bat` in the repository root; `-DryRun` previews. |
| `test-doc-links.ps1` | Fails if any Markdown file links to a file that doesn't exist. |

## `release/`: packaging and release tests

Run in this order by `.github/workflows/release-build.yml`; details in [docs/RELEASE.md](../docs/RELEASE.md).

| Script | What it does |
|---|---|
| `package-release.ps1` | Self-contained win-x64 publish, signing if the owner's certificate is configured, the zip, `FILES.sha256`, `SHA256SUMS.txt`. Calls `release-inventory.ps1`. |
| `release-inventory.ps1` | CycloneDX SBOM and `THIRD-PARTY-NOTICES.md` from the published `deps.json`; licence allow-list plus reviewed exceptions in `license-review.json`. |
| `test-clean-install.ps1` | Zip: checksums, identity, self-check, `--measure`, real starts, clean removal. **Deletes `%LOCALAPPDATA%\ObsidianMM`; use a spare account or VM.** |
| `build-installer.ps1` | Inno Setup installer from the same files. |
| `build-msi.ps1` | WiX 5.0.2 MSI from the same files. |
| `write-release-manifest.ps1` | `release-manifest.json`: every artifact's SHA-256, size and signature state. |
| `test-installer.ps1` | Setup: install, repair, upgrade, conflicts, uninstall, user data kept. **Changes the current user's install; CI or VM only.** |
| `test-msi.ps1` | The same for the MSI, plus major upgrade. **CI or VM only.** |
| `test-signing.ps1` | Signs a copy with a throwaway certificate and proves it isn't treated as a release signature. |
| `assemble-release.ps1` | The final 8-file `ObsidianMM/` release folder from the tested packages. |
| `signing.ps1`, `package-checks.ps1` | Shared functions, dot-sourced by the scripts above. |
