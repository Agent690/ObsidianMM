# Black Myth: Wukong — owner smoke test (Phase 11)

This test runs ObsidianMM against your real game for the first time. Run it only if you are comfortable doing so. Nothing here is automatic: every step that writes to your game folder waits for your click.

## What could change on your PC

- Only `b1\Content\Paks\~mods` inside the game folder. ObsidianMM never writes anywhere else in the game, and it never touches saves.
- ObsidianMM's own data in `%LOCALAPPDATA%\ObsidianMM`: database, library, backups and journal.

## Before you start

1. Close the game.
2. Optional, for extra peace of mind: copy `b1\Content\Paks\~mods` (if it exists) somewhere safe yourself. The check also backs it up.
3. Optional: back up your saves. Their location is not yet verified by ObsidianMM; the reference layout is `b1\Saved\SaveGames` inside the game folder, but it can differ per store. ObsidianMM does not touch saves, but a mod you install might affect them.
4. Pick one small, popular **PAK-only** mod from Nexus (a `.pak` file, or a `.pak` + `.utoc` + `.ucas` set). Do not use mods that need UE4SS, DLLs or Lua scripts; ObsidianMM refuses those for now.

## Steps

1. Build ObsidianMM from the `feature/phase-11-wukong` branch (or `main` once PR #20 is merged) with `build.bat`, then start `ObsidianMM.exe`.
2. **Games:** click Scan. Confirm that Black Myth: Wukong is found at the right folder, and note the store and build shown. Add it.
3. **My Mods:** under **Game verification**, click **Preview the verification check**. Read what it will do. Tick the approval box, then click **Run the check**.
   - Expected result: all seven steps pass.
   - Note the backup folder it shows.
4. **Check a mod archive:** choose the PAK mod you downloaded. Confirm that it is recognised and shows the expected target under `~mods`.
5. **Preview install:** review the exact plan, then click **Install**.
6. Launch the game normally through Steam or Epic. Check whether the mod's effect is visible.
7. Close the game. On My Mods, click **A mod I installed worked in game** only if it really did.
8. Try the lifecycle actions on that mod:
   - Disable it, then check that its file is gone from `~mods`.
   - Enable it again.
   - Click **Check files**.
   - Uninstall it.
   - Use **Undo** to bring it back.
9. If anything looks wrong, stop and note exactly what you saw.

## What to report back

- Store (Steam or Epic) and the build shown on the Games page.
- Result of each of the seven check steps, or the first one that failed and its message.
- Whether the mod loaded in game.
- Anything unexpected in `~mods`, such as files that appeared, disappeared or changed and that you did not expect.
- Screenshots of the My Mods page after steps 3 and 5, if convenient.

## Undoing everything

- Uninstall any mods installed through ObsidianMM (My Mods → Uninstall). This removes only their files.
- To remove the verification: My Mods → **Remove verification**.
- The `~mods` backup from step 3 is in the folder shown by the check (`%LOCALAPPDATA%\ObsidianMM\Library\backups\verification-…\files`).
- Steam's **Verify integrity of game files** restores the original game files. It does not delete `~mods`.
