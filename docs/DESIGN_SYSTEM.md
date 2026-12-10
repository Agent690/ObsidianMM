# Obsidian Glass — approved design direction

Based on the owner's approved dashboard concept: fixed left navigation, Black Myth: Wukong game hero, launch action, four compact summary tiles, installed mods table and a right rail for quick actions, downloads and diagnostics. The approved image is a visual target, not evidence of functionality. Do not ship unlicensed artwork; use placeholder or user-provided licensed art.

## Tokens
Canvas #0B1117; secondary #101820; glass #141C24 at 72–82% opacity; elevated #222D38; cyan #1CE8EA; hover #53F3F4; primary text #EAF7F7; secondary #9FB4BE; muted #6F8792; success #3DDC97; warning #F5C451; error #FF6B6B. Thin 1px cyan focus/active edge, approximately 14–18 DIP radius, low-opacity outer glow, restrained shadows. Use Segoe UI/system fonts, 4/8 DIP spacing grid, readable 13–15 DIP body text. Implement shared WPF ResourceDictionaries, control templates and semantic brush tokens. Dark Acrylic-like effect on supported Windows, opaque fallback elsewhere; never simulate blur using expensive per-row effects. Effects off/reduced-motion mode.

**Readability update (D-023, 2026-12-02):** glass is now a solid colour (the 80 % mix of panel over canvas), the glow is
a thin halo, no text is smaller than 13 DIP before the interface size is applied, and the interface size (100–150 %,
default 115 %) scales the whole window.

## Navigation
Overview, Games, My Mods, Nexus Mods, Downloads, Frameworks, Profiles, Backups, Diagnostics, Settings. Only implemented capabilities appear as actionable; unfinished features are hidden or clearly disabled. Mod details, install preview, conflict review, recovery and confirmation dialogs use shared components. Game context, profile and running status remain visible. Table supports search, filter, sort, keyboard navigation, multi-select and virtualization. Never invent universal load-order controls: show only adapter-supported ordering. Provide empty, loading, offline, permission-denied, error and recovery states.

## Acceptance
Use responsive layouts at 1280x720, 1920x1080, 2560x1440 and 100/125/150/200% scaling; collapse right rail before clipping. Keyboard access, visible focus, accessible names and text/icons in addition to color. Target WCAG 2.2 AA contrast for text/controls; measure actual composited backgrounds. No indefinite GPU redraw when idle. Report real integrity status as unknown/unchecked/verified/drifted, not a guarantee of safety. UI screenshots use synthetic data visibly identified; no fake live metrics.

## V3.3 premium collection
Stable palette IDs; columns: canvas, panel, primary accent, secondary accent (not necessarily text).
| ID | Name | Canvas | Panel | Accent | Secondary |
|---|---|---|---|---|---|
| cyan | Obsidian Cyan (default) | #0B1117 | #141C24 | #1CE8EA | #EAF7F7 |
| neon | Neon Protocol | #080B10 | #17212B | #FCEE09 | #00E5FF |
| crimson | Crimson Shadow | #080808 | #1C1C1C | #D62839 | #E5E5E5 |
| phantom | Phantom Blood | #080608 | #1A1014 | #FF2438 | #870D20 |
| imperial | Imperial Gold | #0B0906 | #211C13 | #D4AF37 | #FFE4A0 |
| titanium | Titanium Platinum | #090C10 | #181D24 | #BFC7D2 | #F1F3F5 |
| celestial | Celestial Dynasty | #0C0907 | #211A14 | #C6A15B | #B91C1C |
| obsidian-pro | Obsidian Pro | #0B1117 | #141C24 | #1CE8EA | #F5B82E |
| violet | Violet Unified | #0C0D15 | #171925 | #B9A1FF | #9370F5 |

Obsidian Pro uses gold `#F5B82E` for primary actions with dark text `#0B1117`. Cyan remains the selection and focus accent.

Text boxes, password boxes and list boxes are outlined with `ControlBorderBrush`, derived per theme to reach 3:1 on every surface (WCAG 2.2 SC 1.4.11, BUG-042). Decorative edges keep `BorderSubtleBrush`.

Shared page patterns from the same kit live in `Themes/Controls.xaml`: `StatusStrip`, `ActionBar` (holds a screen's one forward action), `StatTile`, table rows and header text, `MonoText`, `KeyCap`, stepper dots and `GroupLabelText`. Text in them is never smaller than 14.

### Two design kits, combined (owner decision, 2026-12-10)

The owner supplied two kits: **ObsidianMM V2 Violet Unified** (calm screens, one forward action) and **ObsidianMM Original Glass** (14 reference screenshots: artwork headers, icon tiles, glass panels). The owner asked for both to be applied together. Pages take the Glass look and keep the Violet rules:

| Area | Taken from | Rule |
|---|---|---|
| Page header for a game | Glass | Cover tile, eyebrow label, large name, status in a `StatusStrip`, then an action bar |
| Summary tiles | Glass | Icon from `IconFont` beside label, number and detail; `StatTile` and `StatNumberText` |
| Primary actions | Violet | One `PrimaryButton` per screen |
| Changes to mods | Violet and the product rules | Every change shows its plan first; no switch acts by itself |
| Text size | Product rule | Never below 14 (`ReadabilityTests`) |
| Figures and claims | Both kits' own rules | Nothing invented: no health score, no "Clean" scan result, no storage totals or trends ObsidianMM does not measure |
| Game art and logos | Glass kit's own rule | None shipped; the cover tile shows the game's initials until licensed or owner-made art exists |
| Pages for features that do not exist (Collections, Conflicts, Load Order, Security, Mod Explorer) | Both | Reference only |

Violet Unified comes from the ObsidianMM V2 Violet Unified design kit (`06_Design_Tokens/tokens.json`). Primary actions are solid `#9370F5` with dark text `#0C0D15` (5.42:1, hover 7.23:1); the lighter violet `#B9A1FF` is the accent and focus colour. Measured in CI run 48379546374.

Use shared templates and DynamicResource semantic brushes; atomic palette replacement, live preview/apply/cancel/reset, persisted global and optional per-game preference, adjustable glow and reduced effects. Text colors must be contrast-tested independently of accents. No licensed game art without permission. Sidebar 220–260 DIP, top 56–64, right rail 280–340 collapsible; adapt before clipping. Simple/Advanced/Expert are progressive disclosure, not separate apps. Ctrl+K command palette, global search, quick game switch, details pane, saved filters, density, context menus, task history and notification center. Security settings inside Settings; Mod Doctor inside Diagnostics. Never expose unsupported actions. All destructive actions show exact consequences; mandatory safety controls locked.

Phase 03 note: text, focus and accent-text colours are derived per theme in `Core/Appearance/ThemePalette.Derive()` and tested to WCAG 2.2 AA on every surface. The cyan muted text #6F8792 above failed AA on elevated panels and is replaced by the derived value.
