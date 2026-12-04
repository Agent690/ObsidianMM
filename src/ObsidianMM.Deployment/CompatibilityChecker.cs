using ObsidianMM.Core.Compatibility;
using ObsidianMM.Core.Games;
using ObsidianMM.Core.Installation;
using ObsidianMM.Core.Lifecycle;
using ObsidianMM.Core.Profiles;
using ObsidianMM.Core.Updates;

namespace ObsidianMM.Deployment;

/// <summary>Read-only compatibility check of one game's mods and this PC. Changes nothing.</summary>
public interface ICompatibilityChecker
{
    /// <summary>Checks every installed mod. <paramref name="includeFiles"/> also hashes each enabled mod's files (slower).</summary>
    CompatibilityReport Check(LifecycleGame game, KnownInstallation installation, VerificationStatus? verification, bool includeFiles);

    /// <summary>For an archive about to be installed: which framework versions are confirmed on this build. Null if it is not a framework.</summary>
    CompatibilityCheck? ForNewFiles(LifecycleGame game, IReadOnlyCollection<string> targets, VerificationStatus? verification);
}

/// <summary>Placeholder until the implementation (tests first).</summary>
public sealed class CompatibilityChecker(
    IModRepository mods,
    IModLifecycle lifecycle,
    ISystemFacts system,
    ICompatibilityStore? compatibility = null,
    IModRelationStore? relations = null,
    TimeProvider? time = null) : ICompatibilityChecker
{
    public CompatibilityReport Check(LifecycleGame game, KnownInstallation installation, VerificationStatus? verification, bool includeFiles) =>
        new((time ?? TimeProvider.System).GetUtcNow(), [], []);

    public CompatibilityCheck? ForNewFiles(LifecycleGame game, IReadOnlyCollection<string> targets, VerificationStatus? verification) =>
        mods is null || lifecycle is null || system is null || compatibility is null || relations is null ? null : null;
}
