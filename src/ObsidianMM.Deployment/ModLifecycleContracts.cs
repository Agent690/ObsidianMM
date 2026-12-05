using ObsidianMM.Core.Archives;
using ObsidianMM.Core.Deployment;
using ObsidianMM.Core.Games;
using ObsidianMM.Core.Installation;
using ObsidianMM.Core.Lifecycle;

namespace ObsidianMM.Deployment;

/// <summary>The game whose installed mods are being changed.</summary>
public sealed record LifecycleGame(long InstallationId, string GameRoot, GameProfile Profile)
{
    public InstallationTarget Target => new(InstallationId, GameRoot);

    /// <summary>This installation passed the framework folder check on its current build, so code may be deployed (Phase 15).</summary>
    public bool FrameworksAllowed { get; init; }

    /// <summary>The security level from Settings. Under Maximum no lifecycle action puts code into the game (BUG-031).</summary>
    public SecurityProfile Security { get; init; }
}

/// <summary>
/// One mod's part of a lifecycle plan. <see cref="Skip"/> means there is nothing to do (for example already disabled);
/// <see cref="Refusal"/> means it cannot be done right now. Either way that mod is left alone.
/// </summary>
public sealed record ModChange(
    InstalledMod Mod,
    LifecycleAction Action,
    DeploymentPlan? Plan,
    StagingResult? Staging,
    string? Refusal,
    string? Skip,
    IReadOnlyList<string> Notes)
{
    public bool CanApply => Refusal is null && Skip is null;

    /// <summary>Staged sources for Enable and Repair, kept so a bulk run can rebuild the plan just before it runs.</summary>
    public IReadOnlyList<DeploymentFile> Files { get; init; } = [];
}

/// <summary>
/// An exact, previewable set of mod changes. Applying it runs each change through the deployment coordinator, which
/// re-checks the disk against the plan. Bulk plans report a result per mod.
/// </summary>
public sealed record LifecyclePlan(
    LifecycleGame Game,
    string Title,
    IReadOnlyList<ModChange> Changes,
    IReadOnlyList<string> Blockers,
    HistoryKind? Records,
    long? UndoesEntryId,
    bool? VanillaAfter,
    IReadOnlyList<UninstalledSnapshot> Restores)
{
    /// <summary>A version switch: [disable old, enable new]. If enabling the new version fails, the old one is restored.</summary>
    public bool IsSwitch { get; init; }

    /// <summary>A profile switch (Phase 16): after the files are changed, the target profile becomes active.</summary>
    public ProfileSwitchInfo? ProfileSwitch { get; init; }

    public bool CanApply => Blockers.Count == 0 && (Changes.Any(c => c.CanApply) || Restores.Count > 0 || VanillaAfter is not null || ProfileSwitch is not null);
}

/// <param name="FromWanted">The active profile's choices before the switch, given back to it afterwards.</param>
/// <param name="ReturnProfileId">For a test profile: the profile to go back to.</param>
public sealed record ProfileSwitchInfo(long FromProfileId, long ToProfileId, string ToName, IReadOnlyDictionary<long, bool> FromWanted, long? ReturnProfileId);

public sealed record ModOutcome(string ModName, bool Succeeded, string Message)
{
    /// <summary>True when the run stopped before this change was tried: nothing was changed for it.</summary>
    public bool NotAttempted { get; init; }
}

/// <param name="Stopped">True if the run stopped early (game started, recovery needed, or a change could not be undone).</param>
public sealed record LifecycleResult(IReadOnlyList<ModOutcome> Outcomes, bool Stopped)
{
    public bool AllSucceeded => Outcomes.All(o => o.Succeeded);

    /// <summary>What the run changed and how to undo it, in one or two sentences, e.g. "3 of 5 changed; 1 failed, 1 not attempted. Undo restores all 3."</summary>
    public string Summary { get; init; } = string.Empty;
}

/// <summary>Mod lifecycle as the UI sees it. See <see cref="ModLifecycleService"/>.</summary>
public interface IModLifecycle
{
    IReadOnlyList<InstalledMod> ListInstalled(LifecycleGame game);

    /// <summary>The files an installed version owns in the game folder, for the details pane. Read only.</summary>
    IReadOnlyList<ModFileRecord> ListFiles(long modVersionId) => [];

    bool IsVanilla(LifecycleGame game);

    HistoryEntry? LastUndoable(LifecycleGame game);

    IReadOnlyList<FileCheck> CheckIntegrity(LifecycleGame game);

    Task<LifecyclePlan> PlanAsync(LifecycleGame game, LifecycleAction action, IReadOnlyCollection<long> modVersionIds, CancellationToken cancellationToken);

    Task<LifecyclePlan> PlanVanillaAsync(LifecycleGame game, bool on, CancellationToken cancellationToken);

    Task<LifecyclePlan> PlanUndoAsync(LifecycleGame game, CancellationToken cancellationToken);

    /// <summary>Switches which version of a mod is active (update or rollback). The previous version stays registered.</summary>
    Task<LifecyclePlan> PlanSwitchAsync(LifecycleGame game, long fromVersionId, long toVersionId, CancellationToken cancellationToken);

    /// <summary>Switch the active profile: disable and enable mods so the game matches the other profile (Phase 16).</summary>
    Task<LifecyclePlan> PlanProfileSwitchAsync(LifecycleGame game, long toProfileId, CancellationToken cancellationToken);

    /// <summary>Put the game back to the Last Known Good setup, if every mod in it is still installed with a verified library copy.</summary>
    Task<LifecyclePlan> PlanLastKnownGoodAsync(LifecycleGame game, CancellationToken cancellationToken);

    void Discard(LifecyclePlan plan);

    Task<LifecycleResult> ApplyAsync(LifecyclePlan plan, CancellationToken cancellationToken);
}
