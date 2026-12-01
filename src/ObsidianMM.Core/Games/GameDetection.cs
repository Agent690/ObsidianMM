namespace ObsidianMM.Core.Games;

/// <summary>
/// Validated description of a supported game's install layout. Paths are relative to the game root and use
/// backslashes. <see cref="IsVerified"/> stays false until the layout is confirmed on a real, recorded game build
/// (GAME_COMPATIBILITY.md); unverified profiles may detect games but must not enable mod deployment.
/// </summary>
public sealed record GameProfile(
    string AdapterId,
    string DisplayName,
    int? SteamAppId,
    IReadOnlyList<string> EpicDisplayNames,
    IReadOnlyList<string> RequiredFiles,
    IReadOnlyList<string> RequiredDirectories,
    string ModsRelativePath,
    bool IsVerified)
{
    /// <summary>Process names (without .exe) that mean the game is running. Deployment refuses while any is running.</summary>
    public IReadOnlyList<string> ProcessNames { get; init; } = [];

    /// <summary>The game's Nexus Mods domain (as in nexusmods.com/&lt;domain&gt;/mods), or null if Nexus is not supported.</summary>
    public string? NexusDomain { get; init; }

    /// <summary>Frameworks whose exact layout is known for this game (Phase 15). Empty means frameworks are not offered.</summary>
    public IReadOnlyList<FrameworkProfile> Frameworks { get; init; } = [];

    /// <summary>Where the game may keep its saves (Phase 17). Empty means save snapshots are not offered.</summary>
    public IReadOnlyList<Diagnostics.SaveRootTemplate> SaveRoots { get; init; } = [];

    public FrameworkProfile? FindFramework(string id) =>
        Frameworks.FirstOrDefault(f => string.Equals(f.Id, id, StringComparison.OrdinalIgnoreCase));
}

public enum DetectionSource
{
    Steam,
    Epic,
    Manual,
}

/// <summary>Why a folder is, or is not, a usable install of a game.</summary>
public sealed record InstallValidation(bool IsValid, string RootPath, IReadOnlyList<string> Problems, string? SuggestedRoot)
{
    public static InstallValidation Valid(string root) => new(true, root, [], null);
}

/// <summary>A possible install found by a detector or chosen by the user. Not trusted until validated and confirmed.</summary>
public sealed record GameCandidate(
    string AdapterId,
    string RootPath,
    IReadOnlyList<DetectionSource> Sources,
    string? BuildId,
    InstallValidation Validation);

/// <summary>A game folder the user has confirmed. Stored in the Installations table.</summary>
public sealed record KnownInstallation(long Id, string AdapterId, string RootPath, DetectionSource Source, string? BuildId);

public enum InstallationStatus
{
    /// <summary>Confirmed and still valid at its recorded path.</summary>
    Present,

    /// <summary>Confirmed earlier but the folder is gone or no longer valid, and no replacement was found.</summary>
    Missing,

    /// <summary>Confirmed path is gone but exactly one valid install of the same game was found elsewhere.</summary>
    Moved,
}

public sealed record InstallationCheck(KnownInstallation Installation, InstallationStatus Status, IReadOnlyList<string> Problems, string? NewRootPath);

/// <summary>
/// Outcome of one targeted scan. Nothing here changes stored state; the user confirms new or moved installs explicitly.
/// </summary>
public sealed record ScanResult(
    IReadOnlyList<InstallationCheck> Known,
    IReadOnlyList<GameCandidate> NewCandidates,
    IReadOnlyList<GameCandidate> InvalidCandidates,
    IReadOnlyList<string> AmbiguousAdapters,
    IReadOnlyList<string> Warnings);

public interface IGameDetector
{
    DetectionSource Source { get; }

    /// <summary>Returns possible installs for a profile. Must be read-only and must not throw for malformed launcher data.</summary>
    IReadOnlyList<GameCandidate> Detect(GameProfile profile, ICollection<string> warnings);
}

public interface IGameRepository
{
    IReadOnlyList<KnownInstallation> ListInstallations();

    KnownInstallation AddInstallation(GameProfile profile, string rootPath, DetectionSource source, string? buildId);

    void UpdateRoot(long installationId, string newRootPath);

    void RecordCandidates(IEnumerable<GameCandidate> candidates);
}
