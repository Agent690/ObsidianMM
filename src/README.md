# Source modules

Use this map before adding code. The application is a modular desktop monolith, not a collection of network services. Keep the existing project boundaries; start with the smallest change that satisfies the feature. The [architecture guide](../docs/ARCHITECTURE.md) explains the implementation and diagrams.

| Project | Owns | Direct project references |
|---|---|---|
| [Core](ObsidianMM.Core/) | Domain values, rules, interfaces and pure policies | None |
| [Application](ObsidianMM.Application/) | Application queries and orchestration boundaries | Core |
| [Deployment](ObsidianMM.Deployment/) | Journaled deployment, lifecycle, recovery, saves and ownership | Core |
| [Games](ObsidianMM.Games/) | Bundled adapters, game discovery, classification and running-game checks | Core |
| [Infrastructure](ObsidianMM.Infrastructure/) | SQLite, immutable content, archives, secrets, storage and settings | Core, Application |
| [Providers](ObsidianMM.Providers/) | Nexus and other approved acquisition/provider contracts | Core |
| [Desktop](ObsidianMM.Desktop/) | WPF presentation and composition | All six projects |

## Find the right place

- A pure compatibility, validation or calculation rule belongs in Core. Add a unit test before wiring it into callers.
- An application query coordinates approved Core ports. It must not acquire unrelated file/network authority.
- A game-specific capability belongs in the bundled Games adapter/profile; game-facing writing stays with Deployment and its mandatory controls.
- Persistence and local storage implementations belong in Infrastructure; preserve schema history and rollback evidence.
- Network acquisition goes through Providers, honoring official contracts and user consent.
- Desktop composes services and presents results; do not perform game-file writes in views or view models.

[Scaling and extension checklist](../docs/development/SCALING_GUIDE.md) · [Tests by module](../tests/README.md) · [Architecture rules test](../tests/ObsidianMM.Integration.Tests/ArchitectureTests.cs)
