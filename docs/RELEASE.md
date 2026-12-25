# Release policy and process

ObsidianMM has an unsigned [Windows x64 pre-alpha](https://github.com/Agent690/ObsidianMM/releases/tag/v0.1.0-prealpha-build.1). It passed automated Windows build and installer checks. The owner reported successful Wukong mod gameplay on Steam build `21393610`. The full smoke checklist is pending. See the [release checklist](stabilization/RELEASE_CHECKLIST.md) for open gates.

## What a release is

One self-contained Windows x64 Release build (no .NET install needed) is packaged three ways, from the **same files**.
Names end in `-unsigned` unless the build was signed (see "Signing").

- **Setup (recommended):** `ObsidianMM-Setup-<version>-<commit>-win-x64-unsigned.exe`, built with Inno Setup 6.7.4, pinned and hash-checked (`installer/ObsidianMM.iss`, DECISIONS D-020). An upgrade removes files the previous version shipped that the new one doesn't, if they are unchanged.
  - It installs for the current Windows user into `%LOCALAPPDATA%\Programs\ObsidianMM`, with no administrator prompt.
  - It adds a Start menu shortcut (desktop shortcut optional) and an entry in **Settings → Apps**.
  - Running it again repairs or upgrades the installation in place.
  - Uninstalling removes the program, the shortcuts and ObsidianMM's own `nxm://` handler. It **keeps** `%LOCALAPPDATA%\ObsidianMM`, because that folder holds backups the user may still need.
- **Zip (no installer):** `ObsidianMM-<version>-<commit>-win-x64-unsigned.zip`. Users unpack it to a folder they own (for example `%USERPROFILE%\Apps\ObsidianMM`) and run `ObsidianMM.exe`. It is not portable in the sense of keeping its data next to the program: like the setup, it keeps its data in `%LOCALAPPDATA%\ObsidianMM` (checked by `tools/release/test-clean-install.ps1`). The release scripts still call it "portable" in the generated `README.txt`; changing that is an owner decision (docs plan, F1).
- **MSI (optional, for managed deployment):** `ObsidianMM-<version>-<commit>-win-x64-unsigned.msi`, built with WiX 5.0.2 (`installer/msi/ObsidianMM.wxs`, DECISIONS D-010).
  - Per-user, same folder as the setup, no administrator prompt; `msiexec /i … /qn` works.
  - Repair with `msiexec /fa`; a newer MSI upgrades in place; uninstall keeps the data folder, like the setup.
- **One installation per user** (D-011): the setup and the MSI each refuse to install over the other, or over an unpacked copy in their folder. The message says what to uninstall first. All formats share the data folder, and none of them deletes it.
- ObsidianMM never writes into its own folder. All data lives in `%LOCALAPPDATA%\ObsidianMM`.
- **Next to the zip:**
  - `SHA256SUMS.txt`: the SHA-256 of the zip, the setup, the MSI and the SBOM;
  - `release-manifest.json`: every file with its SHA-256, size and the signature state Windows reports;
  - `ObsidianMM.sbom.cdx.json`: the SBOM, CycloneDX 1.5.
- **Inside the zip:**
  - `LICENSE` (GPL-3.0-or-later) and `NOTICE.md`;
  - `THIRD-PARTY-NOTICES.md` and the SBOM;
  - `README-FIRST.txt`: the unsigned notice, how to run it, where data lives and how to remove it;
  - `FILES.sha256`: the hash of every file.

### The final release folder (D-012)

What gets attached to a release is one folder, assembled by `tools/release/assemble-release.ps1` (CI artifact `ObsidianMM`):

```
ObsidianMM/
├── ObsidianMM-Setup-x64.exe      setup (recommended)
├── ObsidianMM-Setup-x64.msi      per-user MSI (optional)
├── ObsidianMM-x64.zip            zip, no installer
├── SHA256SUMS.txt                SHA-256 of the three packages and the SBOM
├── ObsidianMM.sbom.cdx.json      SBOM (CycloneDX 1.5)
├── README.txt                    version, commit, signature state, install, verify, remove
├── LICENSE                       GPL-3.0-or-later
└── THIRD-PARTY-NOTICES.md
```

The packages are byte-identical copies of the tested, versioned ones above (checked by SHA-256). The plain names carry no
version or "unsigned"; README.txt states both. The versioned files stay in the CI artifact `release-candidate` as the
build record.

## Signing and updates

- **Unsigned, and visibly so:** releases are **not code-signed** today. There is no signing certificate, and the docs require visible disclosure instead of pretending. The final folder's `README.txt` says UNSIGNED at the top, `README-FIRST.txt` inside the zip explains the SmartScreen warning, and users are told to check the SHA-256. The versioned build-record files also say `unsigned` in their names.
- **Signing a draft release:** in **Settings → Secrets and variables → Actions**, add the three repository secrets:
  `OBSIDIANMM_SIGN_PFX_BASE64` (the code-signing certificate with its private key, as a base64-encoded .pfx),
  `OBSIDIANMM_SIGN_PFX_PASSWORD` and `OBSIDIANMM_SIGN_TIMESTAMP_URL` (the certificate issuer's RFC 3161 timestamp server).
  Then run **Actions → Draft release** on `main` with **Require a code-signed draft** selected. The workflow signs
  `ObsidianMM*.exe`/`.dll`, the setup and its uninstaller, and the MSI with SHA-256 and a timestamp.
  Pull request CI and drafts run without the option produce unsigned test packages.
  - The signed-draft run stops if any signing secret is missing or Windows fails to verify a signature. Names drop `-unsigned` only after verification.
  - The certificate is removed from the runner's store after use. The assistant never handles the certificate or its password.
  - `tools/release/test-signing.ps1` checks this path on every run with a throwaway, untrusted certificate on a copy of the exe, and proves such a signature is refused.
- **No automatic updates:** ObsidianMM never updates itself, and there is no update code in the app (THREAT_MODEL.md: unsigned means no automatic updates). Mod update checks for Nexus mods are a separate, opt-in feature.
- **Getting a certificate:** options include buying an OV code-signing certificate or applying to a free open-source signing service. Some services sign in their own cloud instead of handing out a .pfx; that would need a small change to `tools/release/signing.ps1`.

## What every CI run already does (job "Release candidate")

Each step runs on a fresh Windows runner, on every push and pull request:
1. **Secret scan:** gitleaks 8.30.1 checks the whole git history.
   - The tool is pinned by version and SHA-256.
   - Exceptions live in `.gitleaks.toml`: three made-up test keys, limited to `tests/`.
2. **Vulnerability scan:** `dotnet list package --vulnerable --include-transitive` checks every project. A High or Critical finding fails the build.
3. **Package:** `tools/release/package-release.ps1` does a locked restore and a self-contained win-x64 publish, then builds the zip, the checksums, the file manifest and the notices.
4. **SBOM and licence review:** `tools/release/release-inventory.ps1` reads the published `ObsidianMM.deps.json`, which lists exactly what ships, and each package's licence from its `.nuspec`.
   - Anything without a licence, or not on the allow-list (MIT, Apache-2.0, BSD, Zlib, ISC, 0BSD, Unlicense, and `blessing` for SQLite's public-domain dedication), stops the build unless it has a reviewed entry in `tools/release/license-review.json`.
5. **Clean install test:** `tools/release/test-clean-install.ps1` runs on the unpacked zip:
   - checksums, self-contained files, self-check and two `--measure` runs;
   - two real starts on a clean profile, which must stay responsive, create no `nxm` handler and exit cleanly;
   - a redacted log, and no writes into the app folder;
   - then removal: nothing may be left behind.
6. **Setup and MSI:** `tools/release/build-installer.ps1` and `tools/release/build-msi.ps1` package the same files; `tools/release/write-release-manifest.ps1` writes the manifest and cross-checks `SHA256SUMS.txt`.
7. **Setup test** (`tools/release/test-installer.ps1`) and **MSI test** (`tools/release/test-msi.ps1`):
   - silent install, file hashes, exe version details and icon, shortcuts, Apps entry or product registration;
   - self-check and a real start;
   - repair after a deleted file; upgrade in place;
   - the other format refuses to install over it; the setup refuses over an unpacked zip copy;
   - uninstall, after which only the data folder is left; a test file in the data folder survives every step.
8. **Signing self-test:** `tools/release/test-signing.ps1` (see "Signing").
9. **Final folder:** `tools/release/assemble-release.ps1` copies the tested packages into the release layout and checks it.
10. **Upload:** the final folder as the workflow artifact `ObsidianMM`, and the build record as `release-candidate`. The final-folder outer archive uses compression level 0 because the package files are already compressed. The build-record paths, exact package bytes, hashes and release-draft download name are unchanged (D-012). **Nothing is published.**

## Owner steps before the first release

1. **Real-game evidence:** run [SMOKE_TEST_WUKONG.md](guides/SMOKE_TEST_WUKONG.md) (and, optionally, [SMOKE_TEST_STELLAR_BLADE.md](guides/SMOKE_TEST_STELLAR_BLADE.md)) and report the results. No game can be advertised as supported before that.
2. **Nexus Mods:** a public app must be registered with Nexus Mods (API Acceptable Use Policy). Choose one:
   - register ObsidianMM and get its SSO slug; supporting SSO in the app then needs a small follow-up phase;
   - or release with the Nexus Mods features marked "personal API key, testing only".
3. **Signing:** verify production signatures for the stable candidate. Keep the current unsigned testing draft private as recorded in the [release checklist](stabilization/RELEASE_CHECKLIST.md).
4. **Windows check:** on a clean Windows 10 and/or 11 PC or VM (CI uses Windows Server):
   - unpack the release-candidate zip;
   - run `tools/release/test-clean-install.ps1` (it deletes `%LOCALAPPDATA%\ObsidianMM`, so use a spare account or VM);
   - click through the pages with the keyboard at 100% and 150–200% scaling;
   - run `ObsidianMM.exe --measure C:\temp\measure.json` on your reference PC.
5. **Version:** set `InformationalVersion` in `Directory.Build.props` (for example `0.1.0-alpha.1`) and move the CHANGELOG "Unreleased" entries under it, in a PR.
6. **Draft release (one click):** on GitHub, open **Actions → Draft release → Run workflow** (branch `main`). It:
   - refuses to run unless CI has already passed on that exact commit;
   - builds and tests the packages with the same steps as CI (`.github/workflows/release-build.yml`);
   - attaches the 8 files of the final folder to a **draft pre-release** named `v<version>-build.<run>`, with install notes and the SHA-256 list.

   A draft is visible only to repository collaborators. Review it on the **Releases** page, then press **Publish release** yourself. The workflow never publishes, and never replaces an existing release.
7. **Approval and publishing (manual alternative):** after merging, download the `ObsidianMM` artifact from the CI run on `main` and check its SHA-256 against the log. Create the GitHub release yourself, as a draft first, and attach the eight files of that folder. Claude never publishes releases.

## For users: checking a download

```powershell
Get-FileHash .\ObsidianMM-Setup-x64.exe -Algorithm SHA256   # compare with SHA256SUMS.txt
```
