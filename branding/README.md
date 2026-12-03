# Branding

The S08 review candidate uses the original cyan shard draft generated for ObsidianMM on 3 December 2026. The artwork and palette await the owner's approval before distribution.

| File | Use |
|---|---|
| `obsidianmm-cyan-shard.png` | Original transparent source artwork |
| `../src/ObsidianMM.Desktop/Assets/ObsidianMM.ico` | Shared icon for the app, window, sidebar, Inno Setup and MSI |
| `obsidianmm-placeholder-1024.png` and `make_placeholder_icon.py` | Historical placeholder artwork and its generator |

To regenerate the shared icon from the source PNG, run this from the repository root with ImageMagick:

```sh
magick branding/obsidianmm-cyan-shard.png -define icon:auto-resize=256,128,64,48,40,32,24,20,16 src/ObsidianMM.Desktop/Assets/ObsidianMM.ico
```

Obsidian Pro pairs cyan selection and focus with gold primary buttons. Its colors live in `ThemeCatalog.cs`.
