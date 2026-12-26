using System.Globalization;

namespace ObsidianMM.Core.Updates;

/// <summary>A file on a mod site (for Nexus Mods: game domain, mod id, file id). Files are what get versions.</summary>
public sealed record ProviderFileRef(string Provider, string GameDomain, long ModId, long FileId)
{
    public const string Nexus = "nexus";

    public string Key => string.Create(CultureInfo.InvariantCulture, $"{Provider}:{GameDomain}:{ModId}:{FileId}");

    /// <summary>Parses a download target key ("nexus:game:mod:file").</summary>
    public static ProviderFileRef? FromKey(string? key)
    {
        var parts = key?.Split(':');
        return parts is { Length: 4 }
            && long.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out var mod)
            && long.TryParse(parts[3], NumberStyles.None, CultureInfo.InvariantCulture, out var file)
            ? new ProviderFileRef(parts[0], parts[1], mod, file)
            : null;
    }
}

/// <summary>An installed mod version with the provider file it came from.</summary>
public sealed record LinkedVersion(long ModId, long ModVersionId, string ModName, bool Enabled, bool Pinned, string? VersionLabel, ProviderFileRef Source);

public enum UpdateStatus
{
    UpToDate,
    UpdateAvailable,

    /// <summary>Pinned by the user: not checked, never offered.</summary>
    Pinned,

    /// <summary>The installed file is marked old on the site, but no direct replacement is listed.</summary>
    Outdated,

    CheckFailed,
}

public sealed record UpdateCheckResult(LinkedVersion Installed, UpdateStatus Status, string Message)
{
    public long? NewFileId { get; init; }

    public string? NewVersion { get; init; }

    public string? NewFileName { get; init; }
}

public enum CompatibilityState
{
    Tested,
    Incompatible,
    ReviewRequired,
    Unknown,
}

/// <summary>Evidence that a mod version worked (or not) on a game build. Invalidated when the build changes.</summary>
public sealed record CompatibilityRecord(long ModVersionId, string? GameBuild, CompatibilityState State, string Source, DateTimeOffset RecordedUtc, bool Invalidated);

/// <summary>A mod version still in My Mods (enabled or disabled) with evidence on one game build, by name.</summary>
public sealed record ConfirmedVersion(long ModVersionId, string ModName, string? VersionLabel, CompatibilityState State)
{
    public string DisplayName => VersionLabel is { Length: > 0 } label ? ModName + " " + label : ModName;
}

/// <summary>Links between installed versions and provider files, plus pins.</summary>
public interface IProviderLinkStore
{
    /// <summary>The provider file and version a downloaded archive came from (from the download queue), if known.</summary>
    (ProviderFileRef File, string? VersionLabel)? ForArchive(string archiveSha256);

    void Link(long modVersionId, ProviderFileRef file, string? versionLabel);

    ProviderFileRef? ForVersion(long modVersionId);

    IReadOnlyList<LinkedVersion> ListLinked(long installationId);

    void SetPinned(long modVersionId, bool pinned);
}

public interface ICompatibilityStore
{
    void Record(long modVersionId, long installationId, string? gameBuild, CompatibilityState state, string source);

    /// <summary>The newest record per version for an installation.</summary>
    IReadOnlyList<CompatibilityRecord> ListLatest(long installationId);

    /// <summary>
    /// Marks records made on another game build as no longer valid. Returns how many changed. Called only when a known
    /// build has been observed (a verification refresh); a null, empty or blank build changes nothing and returns 0.
    /// </summary>
    int InvalidateOtherBuilds(long installationId, string? currentBuild);

    /// <summary>
    /// The newest evidence per mod version recorded on <paramref name="gameBuild"/> (history, with names). It may be older
    /// than the version's latest note; live checks combine it with <see cref="ListLatest"/> through <see cref="CompatibilityEvidence"/>.
    /// Uninstalling a version removes its evidence.
    /// </summary>
    IReadOnlyList<ConfirmedVersion> ListForBuild(long installationId, string gameBuild);
}

/// <summary>Whether automatic update checks are on (off by default) and when they last ran.</summary>
public interface IUpdateSettingsStore
{
    bool AutomaticChecks { get; set; }

    DateTimeOffset? LastCheckedUtc { get; set; }
}

public static class UpdateRules
{
    public static readonly TimeSpan AutomaticCheckInterval = TimeSpan.FromHours(24);

    /// <summary>Automatic checks only when the user turned them on, and at most once a day.</summary>
    public static bool ShouldCheckAutomatically(bool enabled, DateTimeOffset? lastChecked, DateTimeOffset now) =>
        enabled && (lastChecked is null || now - lastChecked.Value >= AutomaticCheckInterval || lastChecked.Value > now);
}
