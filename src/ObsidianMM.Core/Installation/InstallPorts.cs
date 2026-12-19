using ObsidianMM.Core.Classification;
using ObsidianMM.Core.Lifecycle;
using ObsidianMM.Core.Storage;

namespace ObsidianMM.Core.Installation;

/// <summary>A mod version registered for an install, with the database id of each file it will own.</summary>
public sealed record RegisteredVersion(long ModId, long ModVersionId, IReadOnlyDictionary<string, long> ModFileIdsByTarget);

/// <summary>A mod version that is installed (or registered and disabled) in an installation.</summary>
public sealed record InstalledMod(long ModId, long ModVersionId, string Name, string ArchiveSha256, string OriginalFileName, bool Enabled, int FileCount)
{
    /// <summary>The provider's version label (for example "1.2.0"), when known.</summary>
    public string? VersionLabel { get; init; }

    /// <summary>Pinned versions are never offered updates and are not switched away from.</summary>
    public bool Pinned { get; init; }
}

/// <summary>Mod registry in the database (Mods, ModVersions, ModFiles, Archives, Profiles, ProfileMods).</summary>
public interface IModRepository
{
    /// <summary>
    /// Registers the archive (if new) and a pending mod version with its files. Pending rows have no profile entry.
    /// With <paramref name="existingModId"/> the version is added to that mod (an update) instead of a new mod.
    /// </summary>
    RegisteredVersion RegisterPending(long installationId, string modName, StoredArchive archive, string originalFileName, IReadOnlyList<TargetFile> files, long? existingModId = null);

    /// <summary>Adds the version to the installation's default profile as enabled.</summary>
    void MarkInstalled(long installationId, long modVersionId);

    /// <summary>Removes a pending registration that was never installed (no-op if already removed). Refuses if it is installed or owns files.</summary>
    void DiscardPending(long modVersionId);

    /// <summary>Removes pending registrations left by a crash or by closing the app mid-preview. Returns how many.</summary>
    int CleanupOrphans();

    IReadOnlyList<InstalledMod> ListInstalled(long installationId);

    IReadOnlyList<ModFileRecord> GetFiles(long modVersionId);

    /// <summary>
    /// The files of every mod version <see cref="ListInstalled"/> returns, by version id, in one read (S09: one query per
    /// mod took about 18 s with 10,000 mods). A version without files is absent.
    /// </summary>
    IReadOnlyDictionary<long, IReadOnlyList<ModFileRecord>> GetInstalledFiles(long installationId) =>
        ListInstalled(installationId).ToDictionary(m => m.ModVersionId, m => GetFiles(m.ModVersionId));

    StoredArchive GetArchive(long modVersionId);

    void SetEnabled(long installationId, long modVersionId, bool enabled);

    /// <summary>
    /// Removes an installed version's registration (profile entry, files, version, and the mod if nothing else uses it).
    /// Refuses while any of its files is still deployed. The archive row and library file are kept.
    /// Returns what is needed to register it again.
    /// </summary>
    UninstalledSnapshot RemoveInstalled(long installationId, long modVersionId);

    /// <summary>
    /// BUG-049: after undo registered an uninstalled version again, puts back its load-order place and compatibility notes
    /// from <paramref name="snapshot"/>. Does nothing for what the snapshot doesn't have.
    /// </summary>
    void RestoreDetails(long installationId, long modVersionId, UninstalledSnapshot snapshot)
    {
    }
}

/// <summary>Install mode, security profile and Smart Auto rules.</summary>
public interface IInstallSettingsStore
{
    InstallSettings Load();

    void Save(InstallSettings settings);

    AutomationRule? GetRule(long installationId);

    /// <summary>Creates or replaces the Smart Auto rule for an installation, bound to the current <see cref="InstallPolicy.RulesVersion"/>.</summary>
    AutomationRule EnableSmartAuto(long installationId, IReadOnlyList<PackageKind> kinds);

    void RevokeSmartAuto(long installationId);
}
