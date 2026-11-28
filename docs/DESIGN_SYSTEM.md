# Obsidian Glass — approved design direction

Based on the owner's approved dashboard concept: fixed left navigation, Black Myth: Wukong game hero, launch action, four compact summary tiles, installed mods table and a right rail for quick actions, downloads and diagnostics. The approved image is a visual target, not evidence of functionality. Do not ship unlicensed artwork; use placeholder or user-provided licensed art.

## Tokens
Canvas #0B1117; secondary #101820; glass #141C24 at 72–82% opacity; elevated #222D38; cyan #1CE8EA; hover #53F3F4; primary text #EAF7F7; secondary #9FB4BE; muted #6F8792; success #3DDC97; warning #F5C451; error #FF6B6B. Thin 1px cyan focus/active edge, approximately 14–18 DIP radius, low-opacity outer glow, restrained shadows. Use Segoe UI/system fonts, 4/8 DIP spacing grid, readable 13–15 DIP body text. Implement shared WPF ResourceDictionaries, control templates and semantic brush tokens. Dark Acrylic-like effect on supported Windows, opaque fallback elsewhere; never simulate blur using expensive per-row effects. Effects off/reduced-motion mode.

## Navigation
Overview, Games, My Mods, Nexus Mods, Downloads, Frameworks, Profiles, Backups, Diagnostics, Settings. Only implemented capabilities appear as actionable; unfinished features are hidden or clearly disabled. Mod details, install preview, conflict review, recovery and confirmation dialogs use shared components. Game context, profile and running status remain visible. Table supports search, filter, sort, keyboard navigation, multi-select and virtualization. Never invent universal load-order controls: show only adapter-supported ordering. Provide empty, loading, offline, permission-denied, error and recovery states.

## Acceptance
Use responsive layouts at 1280x720, 1920x1080, 2560x1440 and 100/125/150/200% scaling; collapse right rail before clipping. Keyboard access, visible focus, accessible names and text/icons in addition to color. Target WCAG 2.2 AA contrast for text/controls; measure actual composited backgrounds. No indefinite GPU redraw when idle. Report real integrity status as unknown/unchecked/verified/drifted, not a guarantee of safety. UI screenshots use synthetic data visibly identified; no fake live metrics.
