# Release policy and process

ObsidianMM has **not been released**. This page says what a release is, what every release candidate already gets automatically, and the steps that only the owner can take. The current gate status is in [RELEASE_AUDIT.md](RELEASE_AUDIT.md).

## What a release is

- **One zip per version:** `ObsidianMM-<version>-<commit>-win-x64-unsigned.zip`.
  - It contains a self-contained Windows x64 build, so no .NET install is needed, and there is no installer.
  - Users unpack it to a folder they own and run `ObsidianMM.exe`. No administrator rights are needed.
  - ObsidianMM never writes into its own folder. All data lives in `%LOCALAPPDATA%\ObsidianMM`.
- **A one-click installer:** `ObsidianMM-Setup-<version>-<commit>-win-x64-unsigned.exe`, built from the same files with Inno Setup (`installer/ObsidianMM.iss`).
  - It installs for the current Windows user into `%LOCALAPPDATA%\Programs\ObsidianMM`, with no administrator prompt.
  - It adds a Start menu shortcut (desktop shortcut optional) and an entry in **Settings → Apps**.
  - Uninstalling removes the program, the shortcuts and ObsidianMM's own `nxm://` handler. It **keeps** `%LOCALAPPDATA%\ObsidianMM`, because that folder holds backups the user may still need.
- **Next to the zip:**
  - `SHA256SUMS.txt`: the SHA-256 of the zip, the installer and the SBOM;
  - `ObsidianMM.sbom.cdx.json`: the SBOM, CycloneDX 1.5.
- **Inside the zip:**
  - `LICENSE` (GPL-3.0-or-later) and `NOTICE.md`;
  - `THIRD-PARTY-NOTICES.md` and the SBOM;
  - `README-FIRST.txt`: the unsigned notice, how to run it, where data lives and how to remove it;
  - `FILES.sha256`: the hash of every file.

## Signing and updates

- **Unsigned, and visibly so:** releases are **not code-signed**. There is no signing certificate, and the docs require visible disclosure instead of pretending. The file name says `unsigned`, `README-FIRST.txt` explains the SmartScreen warning, and users are told to check the SHA-256.
- **No automatic updates:** ObsidianMM never updates itself, and there is no update code in the app (THREAT_MODEL.md: unsigned means no automatic updates). Mod update checks for Nexus mods are a separate, opt-in feature.
- **Signing later:** if the owner decides to sign, the same zip process applies to a signed `ObsidianMM.exe`. Options include buying a code-signing certificate or applying to a free open-source signing service. The file name then drops `unsigned`, and this page changes.

## What every CI run already does (job "Release candidate")

Each step runs on a fresh Windows runner, on every push and pull request:
1. **Secret scan:** gitleaks 8.30.1 checks the whole git history.
   - The tool is pinned by version and SHA-256.
   - Exceptions live in `.gitleaks.toml`: three made-up test keys, limited to `tests/`.
2. **Vulnerability scan:** `dotnet list package --vulnerable --include-transitive` checks every project. A High or Critical finding fails the build.
3. **Package:** `tools/package-release.ps1` does a locked restore and a self-contained win-x64 publish, then builds the zip, the checksums, the file manifest and the notices.
4. **SBOM and licence review:** `tools/release-inventory.ps1` reads the published `ObsidianMM.deps.json`, which lists exactly what ships, and each package's licence from its `.nuspec`.
   - Anything without a licence, or not on the allow-list (MIT, Apache-2.0, BSD, Zlib, ISC, 0BSD, Unlicense), stops the build unless it has a reviewed entry in `tools/license-review.json`.
5. **Clean install test:** `tools/test-clean-install.ps1` runs on the unpacked zip:
   - checksums, self-contained files, self-check and two `--measure` runs;
   - two real starts on a clean profile, which must stay responsive, create no `nxm` handler and exit cleanly;
   - a redacted log, and no writes into the app folder;
   - then removal: nothing may be left behind.
6. **Installer:** `tools/build-installer.ps1` builds the setup, and `tools/test-installer.ps1` checks it:
   - silent install, file hashes, shortcuts and a per-user Apps entry;
   - self-check and a real start;
   - an upgrade over the existing install;
   - uninstall, after which only the data folder is left.
7. **Upload:** everything goes up as the workflow artifact `release-candidate-unsigned`. **Nothing is published.**

## Owner steps before the first release

1. **Real-game evidence:** run [SMOKE_TEST_WUKONG.md](SMOKE_TEST_WUKONG.md) (and, optionally, [SMOKE_TEST_STELLAR_BLADE.md](SMOKE_TEST_STELLAR_BLADE.md)) and report the results. No game can be advertised as supported before that.
2. **Nexus Mods:** a public app must be registered with Nexus Mods (API Acceptable Use Policy). Choose one:
   - register ObsidianMM and get its SSO slug; supporting SSO in the app then needs a small follow-up phase;
   - or release with the Nexus Mods features marked "personal API key, testing only".
3. **Signing:** decide whether to stay unsigned (current policy) or to sign.
4. **Windows check:** on a clean Windows 10 and/or 11 PC or VM (CI uses Windows Server):
   - unpack the release-candidate zip;
   - run `tools/test-clean-install.ps1` (it deletes `%LOCALAPPDATA%\ObsidianMM`, so use a spare account or VM);
   - click through the pages with the keyboard at 100% and 150–200% scaling;
   - run `ObsidianMM.exe --measure C:\temp\measure.json` on your reference PC.
5. **Version:** set `InformationalVersion` in `Directory.Build.props` (for example `0.1.0-alpha.1`) and move the CHANGELOG "Unreleased" entries under it, in a PR.
6. **Approval and publishing:** after merging, download `release-candidate-unsigned` from the CI run on `main` and check its SHA-256 against the log. Create the GitHub release yourself, as a draft first, and attach the zip, `SHA256SUMS.txt` and the SBOM. Claude never publishes releases.

## For users: checking a download

```powershell
Get-FileHash .\ObsidianMM-*-win-x64-unsigned.zip -Algorithm SHA256   # compare with SHA256SUMS.txt
```
