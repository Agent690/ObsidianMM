using ObsidianMM.Core.Games;

namespace ObsidianMM.Games;

/// <summary>Which classifier handles archives for a bundled game. Unknown is never routed; such a game is refused.</summary>
public enum GameClassifierKind
{
    Unknown = 0,

    /// <summary>Unreal Engine packages (<c>.pak</c>, IoStore, frameworks) handled by the Unreal package classifier.</summary>
    UnrealPackage = 1,
}

/// <summary>
/// What a bundled game supports. Descriptive only: it is shown and checked, but it never allows a write. Deployment and
/// save restore keep their own rules and the per-installation verification check.
/// </summary>
[Flags]
public enum GameAdapterCapabilities
{
    None = 0,
    Pak = 1,
    IoStore = 2,
    Frameworks = 4,
    SaveSnapshots = 8,
}

/// <summary>
/// The registered descriptor of one bundled, reviewed game profile: its schema version, its classifier and its
/// capabilities. Only descriptors listed in <see cref="GameProfiles.Adapters"/> are routed.
/// </summary>
public sealed record BundledGameAdapter(
    GameProfile Profile,
    int SchemaVersion,
    GameClassifierKind ClassifierKind,
    GameAdapterCapabilities Capabilities)
{
    /// <summary>The only descriptor schema this version of ObsidianMM understands.</summary>
    public const int CurrentSchemaVersion = 1;
}
