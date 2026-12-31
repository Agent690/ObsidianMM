# Mod management use cases

Practical tasks for a supported offline single-player installation. The procedures reflect public main views and existing documentation; the public pre-alpha may have different labels or missing fixes. These are instructions for controlled use, not fresh real-game verification. Follow [feature availability](../FEATURES.md) and [game compatibility](../GAME_COMPATIBILITY.md) first. Back up independently before any game-folder or save change.

## Install one ordinary mod

**When:** you already have a trusted ordinary archive for the selected game.

1. Close the game, select it in **Games**, and back up saves/existing mods separately. Choose **My Mods** and preview **Game verification**. Review the actual changes and approve only if you accept the verification writes. Verification is specific to the installation and game build; repeat after relevant changes when required.
2. Use **Check a mod archive.** Review the classification, options, scope and expected file changes. Prefer **Safe Install** with explicit confirmation. Never approve an unexpected target or unsupported layout; do not weaken mandatory protections.
3. Apply only when the app accepts the current verification and shows a valid install preview. Check task results and installed-mod entry. Launch the game separately only when you choose to test gameplay; record working status only if you saw it work.
4. If it fails, close the game, review **Diagnostics**, and use the relevant previewed disable/uninstall or Undo action if eligible. Do not delete unknown files manually. [Detailed guide](USER_GUIDE.md#4-check-and-install-a-mod).

## Compare two mod setups

**When:** you want a normal profile and a test profile without losing the previous setup.

1. Back up saves independently. In **Profiles**, create a **New test profile** or **New profile**. A new profile starts from the current setup; a test profile is not an isolated OS sandbox.
2. Choose **Preview switch** and review the My Mods plan. Reject a plan showing unexpected changes or unresolved dependency problems. Apply only when all checks permit.
3. When you have personally verified gameplay, mark **Last Known Good**. Use the previewed return/restore action or Vanilla Mode as appropriate, not an assumed automatic rollback. Keep backups.

**Result:** the chosen enabled set is recorded; game/mod compatibility is not guaranteed. [Profiles reference](USER_GUIDE.md#7-profiles).

## Add a downloaded archive without auto-installing

Download legally available mod files through the provider's normal UI, then use **Check a mod archive.** in My Mods. Alternatively, use **Downloads > Watched folders** to select your download folder. Finished supported archives can be copied into the app library and must still be checked before install. The original stays in place. No automatic install is implied. [Downloads reference](USER_GUIDE.md#8-nexus-mods-and-downloads).

## Share or import a profile

Open **Profiles > Export**. This is a manifest of the listed mods, versions, archive hashes and relationships, not a mod archive or license to redistribute. Inspect exported content before sharing. **Import a profile.** matches locally available mods and reports missing ones; confirm the new profile separately. It does not download, install or switch automatically. Do not share your saves, personal keys or private data.

## Investigate a conflict or launch problem

Close the game. Open **Diagnostics > Run checks** and review individual findings. In My Mods, use **Check files** or **Check compatibility**; inspect the result and preview any repair. Display sorting does not change actual game load order. Declare known relationships in Profiles rather than guessing a winning file. Do not mistake this for a universal automatic conflict resolver. See [troubleshooting](TROUBLESHOOTING.md).

## Back up or restore saves

Close the game. Use **Backups > Back up saves now**. Check the snapshot entry and retain an independent backup. To restore, choose **Preview restore**, confirm the exact save targets, and consider cloud-save synchronization before applying. Keep the newly made snapshot of current saves. If the preview or validation is uncertain, stop. [Save backups](USER_GUIDE.md#10-save-backups).

## Recover after an interrupted operation

Do not repeatedly retry an installation. Read the recovery status and individual findings in **Diagnostics**. Leave uncertain journals and backups intact. Use only the app's approved recovery action when the state and preview permit, and report unexplained or blocked cases privately as needed. A prior successful startup or an empty list does not prove recovery is safe. [Troubleshooting](TROUBLESHOOTING.md#interrupted-change-or-power-loss).

[User handbook](README.md)
