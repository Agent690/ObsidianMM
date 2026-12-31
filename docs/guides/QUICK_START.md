# Quick start: your first mod preview

**Goal:** reach a readable file-change preview for one supported game without applying any game-file changes. This is a guided procedure, checked against the public main source and existing user documentation, not a newly executed game smoke test. Button labels may differ in the older public build.

## Before you begin

- Windows 10/11 x64; a supported offline game. Check [compatibility and evidence](../GAME_COMPATIBILITY.md).
- Keep independent copies of your saves and existing mods. Close the game. Use a trusted small ordinary mod archive, not a framework or unknown executable.
- Review the [release gates](../stabilization/RELEASE_CHECKLIST.md). The public build is an unsigned pre-alpha; newer source changes are not a released installer. Do not bypass Windows warnings or assume deployment is risk-free.

## 1. Install the available test build

Follow the [download and checksum procedure](../../README.md#install-the-windows-pre-alpha). Download the package and checksum from the same release. Stop if they do not match. Open the app from the Start menu (setup) or its extracted folder (ZIP). No game launch is needed.

## 2. Select a game

Open **Games**. Choose **Scan for games** or **Add game folder.** for a supported installation. Select **Use this game**. The selected game should be marked in use. If the app cannot recognize it, don't select a random folder or rename files; see [troubleshooting](TROUBLESHOOTING.md).

## 3. Preview a local archive

Open **My Mods** and choose **Check a mod archive.** Select a ZIP, 7z, or RAR for the correct game. Review the classification and planned targets. Unknown layouts, unsafe files or unsupported content may be refused. Archive inspection may copy and stage content inside the app library; this is not a claim of zero local storage changes.

## 4. Stop before applying

A valid preview is the success criterion. Do not approve game-folder verification or an installation just to finish this tutorial. Preview-only does not prove that the mod works in the game. If you decide to proceed later, use the [installation use case](USE_CASES.md#install-one-ordinary-mod), including backups, game-build verification and separate consent.

[User handbook](README.md)
