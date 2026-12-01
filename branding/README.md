# Branding

**The current icon is a PLACEHOLDER** (DECISIONS D-009). It's an original mark — a cyan ring around a faceted
obsidian diamond on the Obsidian Cyan background — made so the app, installers and Start-menu entries have a
recognisable icon while the approved "ObsidianMM OG" logo is pending (BUG_TRACKER MISS-004, roadmap S08).

| File | Use |
|---|---|
| `obsidianmm-placeholder-1024.png` | Source artwork (1024 px) |
| `make_placeholder_icon.py` | Regenerates the source and the icon (Python 3 + Pillow) |
| `../src/ObsidianMM.Desktop/Assets/ObsidianMM.ico` | The one icon file everything uses: exe, window, Zip shortcut, Inno setup, MSI (16–256 px) |

## Replacing it with the approved logo

1. Get the artwork from the owner with confirmed rights (release gate "Artwork rights").
2. Produce a multi-size `.ico` (16, 20, 24, 32, 40, 48, 64, 128, 256 px) and overwrite
   `src/ObsidianMM.Desktop/Assets/ObsidianMM.ico`. Nothing else needs to change: the exe, the window, both installers
   and their uninstall entries all read that file.
3. Replace this README's first paragraph, remove "PLACEHOLDER" from the csproj comment, and record it in DECISIONS.md.
