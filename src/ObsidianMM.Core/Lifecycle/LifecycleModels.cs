using ObsidianMM.Core.Storage;

namespace ObsidianMM.Core.Lifecycle;

/// <summary>One file a registered mod version deploys, as recorded at install time.</summary>
public sealed record ModFileRecord(long ModFileId, string TargetRelativePath, string Sha256, long SizeBytes);

/// <summary>What can be done to an installed mod (SMART_MOD_ENGINE.md). All of them go through the deployment coordinator.</summary>
public enum LifecycleAction
{
    /// <summary>Deploy a disabled mod's files again from its library archive.</summary>
    Enable,

    /// <summary>Remove the mod's files from the game; registration and archive stay.</summary>
    Disable,

    /// <summary>Remove files and registration; the archive stays in the library.</summary>
    Uninstall,

    /// <summary>Disable, then enable again from the library copy.</summary>
    Reinstall,

    /// <summary>Put missing or changed files back. Changed files are backed up first.</summary>
    Repair,
}

public enum FileHealth
{
    Ok,
    Missing,

    /// <summary>The file is there but its content is not what ObsidianMM installed.</summary>
    Changed,
}

public sealed record FileCheck(long ModVersionId, string ModName, ModFileRecord File, FileHealth Health);

/// <summary>Kinds of change that can be undone.</summary>
public enum HistoryKind
{
    Install,
    Enable,
    Disable,
    Uninstall,
    VanillaOn,
    VanillaOff,

    /// <summary>One version of a mod was switched for another (update or rollback). Ids: [from, to].</summary>
    Switch,

    /// <summary>The active profile was switched. Ids: [from profile, to profile].</summary>
    Profile,
}

/// <summary>Everything needed to register an uninstalled mod again from the library (for undo).</summary>
public sealed record UninstalledSnapshot(string ModName, StoredArchive Archive, string OriginalFileName, IReadOnlyList<ModFileRecord> Files, bool WasEnabled)
{
    /// <summary>Where the version came from, so undoing the uninstall restores its update link.</summary>
    public Updates.ProviderFileRef? Source { get; init; }

    public string? VersionLabel { get; init; }

    /// <summary>BUG-049: its place in the active profile's load order, so undo puts it back there. Null in entries from before.</summary>
    public long? SortOrder { get; init; }

    /// <summary>BUG-049: its compatibility notes for this installation (such as the owner's "works in game"). Null in entries from before.</summary>
    public IReadOnlyList<UninstalledEvidence>? Evidence { get; init; }
}

/// <summary>One compatibility note of an uninstalled version, kept as stored so undo can write it back unchanged.</summary>
public sealed record UninstalledEvidence(string? GameBuild, string State, string Source, string RecordedUtc, string? InvalidatedUtc);

public sealed record HistoryEntry(
    long Id,
    long InstallationId,
    HistoryKind Kind,
    IReadOnlyList<long> ModVersionIds,
    IReadOnlyList<UninstalledSnapshot> Snapshots,
    DateTimeOffset CreatedUtc);

/// <summary>Undo history and Vanilla Mode state, per installation.</summary>
public interface ILifecycleHistory
{
    long Record(long installationId, HistoryKind kind, IReadOnlyList<long> modVersionIds, IReadOnlyList<UninstalledSnapshot>? snapshots = null);

    /// <summary>The newest change that has not been undone, if any.</summary>
    HistoryEntry? LastUndoable(long installationId);

    void MarkUndone(long entryId);

    /// <summary>Mod versions that Vanilla Mode disabled, or null when Vanilla Mode is off.</summary>
    IReadOnlyList<long>? GetVanillaSet(long installationId);

    void SetVanillaSet(long installationId, IReadOnlyList<long>? modVersionIds);
}
