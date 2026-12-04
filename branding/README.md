# Branding

The original cyan shard artwork was generated for ObsidianMM and merged by the repository owner with the Obsidian Pro palette in [PR #100](https://github.com/Agent690/ObsidianMM/pull/100).

| File | Use |
|---|---|
| `obsidianmm-cyan-shard.png` | Original transparent source artwork |
| `../src/ObsidianMM.Desktop/Assets/ObsidianMM.ico` | Shared icon for the app, window, sidebar, Inno Setup and MSI |
| [Placeholder artwork](history/obsidianmm-placeholder-1024.png) and [generator](history/make_placeholder_icon.py) | Historical placeholder artwork and its generator |

To regenerate the shared icon from the source PNG, run this from the repository root with ImageMagick:

```sh
magick branding/obsidianmm-cyan-shard.png -define icon:auto-resize=256,128,64,48,40,32,24,20,16 src/ObsidianMM.Desktop/Assets/ObsidianMM.ico
```

Obsidian Pro pairs cyan selection and focus with gold primary buttons. Its colors live in `ThemeCatalog.cs`.
