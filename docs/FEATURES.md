# Features and availability

ObsidianMM is a Windows mod manager for supported offline single-player games. **Pre-alpha, testing only.** The public download is build 1 from 2 December 2026. The table below describes capabilities in the public source tree at the documentation review, not a guarantee that every feature is present or working in that older installer. The source may contain unreleased fixes. See [current build and release evidence](stabilization/CURRENT_STATUS.md) and [changelog](../CHANGELOG.md). No new real-game or final release acceptance is claimed here.

| Capability | Where to start | Availability and evidence limits |
|---|---|---|
| Supported game detection and selection | Games | Black Myth: Wukong and Stellar Blade adapters. Wukong has owner-reported gameplay evidence on one build; Stellar Blade has synthetic coverage only. [Compatibility](GAME_COMPATIBILITY.md) |
| Archive inspection and planned file changes | My Mods | ZIP, 7z and RAR with supported layouts; per-installation and build verification before game writes. No universal mod compatibility. |
| Managed enable, disable, repair, uninstall and undo | My Mods | Preview and eligibility depend on current state, ownership and recovery. Undo may be unavailable. |
| Profiles and Last Known Good | Profiles | Enabled-mod sets, previewed switches, explicit test profile and restore. Test profiles are not OS sandboxes. |
| Declared mod relationships | Profiles | Record known needs/conflicts. Display sort does not change game load order; no universal automatic conflict solver. |
| Profile manifests | Profiles | Import/export source controls for mods, versions and relationships; import matches local files and reports missing items, not automatic download/install. |
| Frameworks | Frameworks | Recognized layouts and required consent; compatible adapters only. Game-loaded code carries risk. |
| Nexus downloads and update checks | Nexus Mods, Downloads, My Mods | Personal-key private testing; simulated provider coverage, registration and live qualification pending. Manual archive import remains available. |
| Save snapshots and restore preview | Backups | Close game, review detected saves, retain independent backups and consider cloud synchronization. |
| Mod Doctor and diagnostic reports | Diagnostics | Read-only findings and optional report export. Review personal information before sharing. |
| Appearance and accessibility | Settings | Newer public source has theme, sizing, compact spacing and reduced effects. Screens and controls may differ in build 1. |

## Not promised

Other games are not supported unless an adapter is specifically qualified. Universal load-order changes, arbitrary plugin execution, multiplayer cheating or game-process memory editing are outside scope. New capabilities must be verified and documented before being presented as available. Stable release is on hold: see the [release checklist](stabilization/RELEASE_CHECKLIST.md) for remaining gates.

[User handbook](guides/README.md) | [Support](../SUPPORT.md)
