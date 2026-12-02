# Stellar Blade — owner smoke test (Phase 18)

This test runs ObsidianMM against your real Stellar Blade install for the first time. Run it only if you want to, and only after the Wukong smoke test (SMOKE_TEST_WUKONG.md) has gone well. Nothing is automatic: every step that writes to your game folder waits for your click.

## What could change on your PC

- Only `SB\Content\Paks\~mods` inside the game folder. ObsidianMM never writes anywhere else in the game.
- Saves are read only when you take a save backup, and changed only if you restore one.
- ObsidianMM's own data in `%LOCALAPPDATA%\ObsidianMM`.

## Before you start

1. Close the game.
2. Optional: copy `SB\Content\Paks\~mods` (if it exists) somewhere safe yourself. The check also backs it up.
3. Pick one small, popular **PAK-only** mod from the Stellar Blade section of Nexus Mods: a `.pak` file, or a `.pak` + `.utoc` + `.ucas` set. Do not use mods that go into `LogicMods` or need UE4SS; ObsidianMM refuses those for this game.

## Steps

1. Start ObsidianMM. **Games:** click Scan. Confirm that Stellar Blade is found at the right folder, and note the store and build. Add it.
2. If Black Myth: Wukong is also added, click **Use this game** on Stellar Blade. The top bar should then say "Stellar Blade".
3. **Backups:** click **Back up saves now**. Note which save locations show "found". If none are found, report where your saves really are.
4. **My Mods:** preview and run the verification check. Expected result: every step passes. There is no framework step for this game.
5. Check the mod archive. Confirm that the target is under `SB\Content\Paks\~mods`.
6. Preview the install, then click **Install**.
7. Launch the game through Steam or Epic and check whether the mod's effect is visible. Close the game.
8. On My Mods, click **A mod I installed worked in game** only if it really did.
9. Try the lifecycle actions on that mod: **Disable**, **Enable**, **Check files**, **Uninstall**, then **Undo**.
10. Click **Use this game** on Wukong again, and check that My Mods shows only Wukong's mods.

## What to report back

- Store and build shown on the Games page.
- Which save locations were found (step 3).
- The result of each check step, or the first one that failed and its message.
- Whether the mod loaded in game.
- Anything unexpected in `~mods`, or in the other game's folder.

## Undoing everything

- Uninstall any mods installed through ObsidianMM (My Mods → Uninstall). This removes only their files.
- To remove the verification: My Mods → **Remove verification**.
- Steam's **Verify integrity of game files** restores the original game files. It does not delete `~mods`.
