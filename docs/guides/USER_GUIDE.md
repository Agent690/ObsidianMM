# ObsidianMM user guide

How to use ObsidianMM, page by page. Button names are written as they appear in the app.

> **Pre-alpha.** ObsidianMM has not been tested on a real game yet. Before using it on yours, back up your game's mods
> folder and saves yourself. The first real-game check is described in [SMOKE_TEST_WUKONG.md](SMOKE_TEST_WUKONG.md).

## Contents

1. [Before you start](#1-before-you-start)
2. [Add your game](#2-add-your-game)
3. [Run the verification check](#3-run-the-verification-check)
4. [Check and install a mod](#4-check-and-install-a-mod)
5. [Manage installed mods](#5-manage-installed-mods)
6. [Frameworks](#6-frameworks)
7. [Profiles](#7-profiles)
8. [Nexus Mods and downloads](#8-nexus-mods-and-downloads)
9. [Updates](#9-updates)
10. [Save backups](#10-save-backups)
11. [Diagnostics](#11-diagnostics)
12. [Settings](#12-settings)
13. [If something goes wrong](#13-if-something-goes-wrong)

## 1. Before you start

- **Test targets:** Windows 10 or 11 (64-bit), and Black Myth: Wukong or Stellar Blade from Steam, the Epic Games Store
  or a folder you choose. Consumer Windows and real-game smoke tests are pending ([GAME_COMPATIBILITY.md](../GAME_COMPATIBILITY.md)).
- **Install ObsidianMM** with the setup from a test build; see "Download a test build" in the [README](../../README.md).
  No administrator rights are needed.
- **Close the game** whenever you change mods. ObsidianMM checks the game at write boundaries and defers rollback if it detects a running game.
- **Your data** (library, backups, settings) is kept in `%LOCALAPPDATA%\ObsidianMM`, also after uninstalling.
- **Keyboard:** <kbd>Ctrl</kbd>+<kbd>K</kbd> opens the command palette, which can go to any page.

## 2. Add your game

On **Games**:

1. Click **Scan for games**. ObsidianMM looks in Steam and the Epic Games Store and reads nothing else. Games it finds
   are listed under **Found on this PC**; folders that look like a game but can't be used are listed under
   **Found but not usable**, with the reason.
2. Click **Add game**, or **Add game folder…** to choose the folder yourself.
3. Under **Your games**, click **Use this game** to make it the game every page works on. If the game moved, **Use new
   folder** points ObsidianMM at the new place.

## 3. Run the verification check

Mods go into your real game folder only after this check has passed on your PC and your game's current build. A game
update voids it, and the check must be run again.

On **My Mods**, under **Game verification**:

1. Click **Preview the verification check**. **What the check will do** lists every step: it backs up the mods folder,
   writes and removes one small text file, and proves that every other file is unchanged.
2. Tick **I approve running this check on my game folder.** and click **Run the check**.
3. After you have installed a mod and seen it work in game, click **A mod I installed worked in game**. That is recorded
   separately and only on your word.

Until the check passes, installs are shown as dry runs: you see exactly what would happen, and nothing changes.

## 4. Check and install a mod

On **My Mods**:

1. Click **Check a mod archive…** and choose a `.zip`, `.7z` or `.rar`. ObsidianMM copies it into its library, unpacks
   the copy into a private folder within size and time limits, and scans it with Microsoft Defender when that is
   available. It never runs anything from the archive.
2. Read the result. **What this is** says what kind of mod it is; **Would be installed to** lists every file and where
   it would go. If the archive holds several versions, choose one under **Options in this archive**. Anything it
   doesn't recognise stops the check instead of being guessed at.
3. Choose how much you confirm:
   - **Mode:** **Safe Install** (you approve every install; the default), **Smart Auto** (installs PAK and IoStore mods
     without asking, only after you turn on the rule for this game), or **Advanced Manual** (you pick options and paths
     yourself, within the same safety rules).
   - **Security:** **Balanced**, or **Maximum (a clean scan is required)**, which also blocks code mods.
4. Click **Install**. ObsidianMM checks everything again, then makes the change with a backup and a journal, so it can
   be undone.

## 5. Manage installed mods

Under **Installed mods** on **My Mods**:

- **Per mod:** **Repair**, **Reinstall**, **Uninstall**, **It works in game**, and **Mod page** (for mods from Nexus Mods).
- **Several at once:** tick mods, then **Enable selected**, **Disable selected** or **Uninstall selected**. Only the mods
  you can see are changed.
- **Search:** with ten or more installed mods, a search box appears. It finds mods by name, version or archive file
  name, and the list shows up to 200 at a time.
- **Every change shows its plan first.** Nothing happens until you click **Apply**. If a change to several mods stops
  part-way (the game started, or one failed), the result says how many changed and what Undo will restore.
- **Undo:** the button names the last change it can undo ("Undo …"). **Vanilla Mode** disables all managed mods at once;
  **Leave Vanilla Mode** switches back.
- **Check files** compares the installed files with their recorded content; **Repair all** puts changed or missing files
  back, after showing you the plan. Files ObsidianMM didn't install are never touched.

## 6. Frameworks

**Frameworks** is for code the game loads at start: for Black Myth: Wukong, UE4SS and CSharpLoader. ObsidianMM never runs
this code; the game does.

- **Install from an archive…** installs a framework only in its exact, known layout, after the verification check has
  also covered the framework folder, and with your separate consent each time.
- Mods that need a framework are enabled after it and disabled before it. A framework can be disabled, uninstalled or
  undone like any other mod.

## 7. Profiles

On **Profiles**, each profile remembers which installed mods are enabled.

- **New profile** starts as a copy of the current setup. **Switch to this profile** shows a preview on My Mods first,
  and the switch can be undone.
- **New test profile** is for trying things out; **Go back** returns to where you came from. It is not a sandbox.
- **It all works in game: mark as Last Known Good** saves the current setup; **Restore Last Known Good** goes back to it
  with a preview.
- **Mod relationships:** record that a mod **needs** or **conflicts with** another. Needed mods are enabled first; mods
  that conflict are never enabled together.
- **Export** saves a profile's list of mods and versions (not the mods themselves) to share or keep.

## 8. Nexus Mods and downloads

ObsidianMM uses the network only for what you do with Nexus Mods.

On **Nexus Mods**:

1. Paste your personal API key (Nexus Mods → Account settings → API Keys) and click **Connect**. It is checked with
   Nexus Mods and stored encrypted for your Windows user. **Disconnect** removes it.
2. Turn on **Open "Mod Manager Download" links with ObsidianMM**, then click **Mod Manager Download** on a mod's Files tab,
   or paste the `nxm://` link and click **Add to queue**. Turning the option off restores the previous per-user handler if it still points to ObsidianMM.

On **Downloads**, the queue runs one download at a time and never downloads the same file twice. An interrupted download
can resume if the server confirms that the partial file matches. ObsidianMM asks Nexus Mods to verify finished downloads. A mismatch blocks import. If Nexus Mods cannot be reached, the download is marked unverified. Click **Check in My Mods** to check and install it as in section 4.

**Watched folders** (optional): **Add folder…** for the folder your browser saves to. When a `.zip`, `.7z` or `.rar`
there has finished downloading, ObsidianMM copies it into its library and lists it under **Found archives**. Your file
stays where it is, and nothing is installed.

## 9. Updates

On **My Mods**, **Check for updates** asks Nexus Mods about your installed mods. **Check automatically once a day** is
off by default. A new version is added disabled with **Get update**; **Switch to this version** changes over with a
preview, and switching back is a rollback.

## 10. Save backups

On **Backups**, **Back up saves now** copies your save files with the game closed and checks every copy before keeping
it. **Restore…** shows exactly what would change, and keeps a snapshot of your current saves first. If your game uses
Steam Cloud, the preview reminds you that Steam may replace a restored save.

## 11. Diagnostics

- **Check and launch the game** runs Mod Doctor first and starts the game only when nothing critical is found. Starting
  the game from Steam or a shortcut skips these checks. **Back up saves first** takes a snapshot before launching.
- **Mod Doctor** (**Run checks**) is read-only: it lists what it found, the evidence and what to do.
- **Storage** shows what ObsidianMM keeps. **Review unused archives…** lists archives nothing uses any more; removing
  them can't be undone.
- **Save a report…** writes a file you can attach to a bug report. Your user name, PC name, Steam ID, e-mail, keys and
  signed links are removed first, and nothing is ever sent. **Open log folder** shows the logs, kept for 14 days.

## 12. Settings

**Appearance:** adjust interface detail, text and layout size, compact spacing and glow, or turn on **Reduced effects**
for slower PCs or remote desktop. The existing saved colors remain in use; theme selection is no longer offered.
Click **Apply** to keep the change, or **Reset to defaults** to reset the editable settings without changing saved colors.

## 13. If something goes wrong

- **ObsidianMM closed or the PC lost power during a change:** at the next start it finishes or undoes the change from
  its journal before anything else, and says what it did.
- **It can't tell whether an interrupted change is safe to undo:** changes to that game are locked, and Diagnostics
  explains what to review. Nothing is guessed.
- **A mod breaks the game:** disable or uninstall it, use Undo or Vanilla Mode, or restore Last Known Good.
- **Uninstalling ObsidianMM** removes the program and keeps `%LOCALAPPDATA%\ObsidianMM`. Disable or uninstall your mods
  in the app first if you want the game folder back to how it was.
- **Getting help:** [SUPPORT.md](../../SUPPORT.md).
