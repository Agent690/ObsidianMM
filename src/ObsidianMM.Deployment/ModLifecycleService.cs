using ObsidianMM.Core.Archives;
using ObsidianMM.Core.Classification;
using ObsidianMM.Core.Deployment;
using ObsidianMM.Core.Games;
using ObsidianMM.Core.Installation;
using ObsidianMM.Core.Lifecycle;
using ObsidianMM.Core.Storage;
using ObsidianMM.Core.Updates;

namespace ObsidianMM.Deployment;

/// <summary>The game whose installed mods are being changed.</summary>
public sealed record LifecycleGame(long InstallationId, string GameRoot, GameProfile Profile)
{
    public InstallationTarget Target => new(InstallationId, GameRoot);

    /// <summary>This installation passed the framework folder check on its current build, so code may be deployed (Phase 15).</summary>
    public bool FrameworksAllowed { get; init; }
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

    public bool CanApply => Blockers.Count == 0 && (Changes.Any(c => c.CanApply) || Restores.Count > 0 || VanillaAfter is not null);
}

public sealed record ModOutcome(string ModName, bool Succeeded, string Message);

/// <param name="Stopped">True if the run stopped early (game started, recovery needed, or a change could not be undone).</param>
public sealed record LifecycleResult(IReadOnlyList<ModOutcome> Outcomes, bool Stopped)
{
    public bool AllSucceeded => Outcomes.All(o => o.Succeeded);
}

/// <summary>Mod lifecycle as the UI sees it. See <see cref="ModLifecycleService"/>.</summary>
public interface IModLifecycle
{
    IReadOnlyList<InstalledMod> ListInstalled(LifecycleGame game);

    bool IsVanilla(LifecycleGame game);

    HistoryEntry? LastUndoable(LifecycleGame game);

    IReadOnlyList<FileCheck> CheckIntegrity(LifecycleGame game);

    Task<LifecyclePlan> PlanAsync(LifecycleGame game, LifecycleAction action, IReadOnlyCollection<long> modVersionIds, CancellationToken cancellationToken);

    Task<LifecyclePlan> PlanVanillaAsync(LifecycleGame game, bool on, CancellationToken cancellationToken);

    Task<LifecyclePlan> PlanUndoAsync(LifecycleGame game, CancellationToken cancellationToken);

    /// <summary>Switches which version of a mod is active (update or rollback). The previous version stays registered.</summary>
    Task<LifecyclePlan> PlanSwitchAsync(LifecycleGame game, long fromVersionId, long toVersionId, CancellationToken cancellationToken);

    void Discard(LifecyclePlan plan);

    Task<LifecycleResult> ApplyAsync(LifecyclePlan plan, CancellationToken cancellationToken);
}

/// <summary>
/// Enable, disable, uninstall, reinstall, repair, bulk changes, Vanilla Mode and undo (Phase 10, SMART_MOD_ENGINE.md).
/// Disable keeps the registration and archive; uninstall removes the registration and keeps the archive. Files shared
/// with another mod stay until their last owner leaves. Repair never silently overwrites: a changed file is shown in
/// the plan and backed up before it is replaced. Vanilla Mode only disables mods ObsidianMM manages.
/// </summary>
public sealed class ModLifecycleService(
    IContentLibrary library,
    IArchiveStager stager,
    DeploymentCoordinator coordinator,
    IModRepository mods,
    ILifecycleHistory history,
    StoragePaths paths,
    IProviderLinkStore? links = null) : IModLifecycle
{
    public IReadOnlyList<InstalledMod> ListInstalled(LifecycleGame game)
    {
        ArgumentNullException.ThrowIfNull(game);
        return mods.ListInstalled(game.InstallationId);
    }

    public bool IsVanilla(LifecycleGame game)
    {
        ArgumentNullException.ThrowIfNull(game);
        return history.GetVanillaSet(game.InstallationId) is not null;
    }

    public HistoryEntry? LastUndoable(LifecycleGame game)
    {
        ArgumentNullException.ThrowIfNull(game);
        return history.LastUndoable(game.InstallationId);
    }

    /// <summary>Compares every file of every enabled mod with what was installed. Read-only.</summary>
    public IReadOnlyList<FileCheck> CheckIntegrity(LifecycleGame game)
    {
        ArgumentNullException.ThrowIfNull(game);
        var result = new List<FileCheck>();
        foreach (var mod in mods.ListInstalled(game.InstallationId).Where(m => m.Enabled))
        {
            result.AddRange(Check(game, mod, mods.GetFiles(mod.ModVersionId)));
        }

        return result;
    }

    // ───────────────────────────── Planning (read-only for the game folder) ─────────────────────────────

    public async Task<LifecyclePlan> PlanAsync(LifecycleGame game, LifecycleAction action, IReadOnlyCollection<long> modVersionIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(modVersionIds);
        var installed = mods.ListInstalled(game.InstallationId).Where(m => modVersionIds.Contains(m.ModVersionId)).ToList();
        var changes = new List<ModChange>();
        foreach (var mod in installed)
        {
            changes.Add(await PlanChangeAsync(game, mod, action, cancellationToken).ConfigureAwait(false));
        }

        changes = CheckFrameworks(game, changes);
        var kind = action switch
        {
            LifecycleAction.Enable => HistoryKind.Enable,
            LifecycleAction.Disable => HistoryKind.Disable,
            LifecycleAction.Uninstall => HistoryKind.Uninstall,
            _ => (HistoryKind?)null,
        };

        var title = string.Create(System.Globalization.CultureInfo.CurrentCulture,
            $"{action} {(installed.Count == 1 ? installed[0].Name : $"{installed.Count} mods")}");
        return Seal(game, title, changes, kind, null, null, []);
    }

    /// <summary>Vanilla Mode: disable every enabled managed mod. Files ObsidianMM did not install are never touched.</summary>
    public async Task<LifecyclePlan> PlanVanillaAsync(LifecycleGame game, bool on, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(game);
        var set = history.GetVanillaSet(game.InstallationId);
        var installed = mods.ListInstalled(game.InstallationId);
        var changes = new List<ModChange>();

        if (on)
        {
            if (set is not null)
            {
                return Blocked(game, "Turn on Vanilla Mode", "Vanilla Mode is already on.");
            }

            foreach (var mod in installed.Where(m => m.Enabled))
            {
                changes.Add(await PlanChangeAsync(game, mod, LifecycleAction.Disable, cancellationToken).ConfigureAwait(false));
            }

            return Seal(game, "Turn on Vanilla Mode", CheckFrameworks(game, changes), HistoryKind.VanillaOn, null, true, []);
        }

        if (set is null)
        {
            return Blocked(game, "Leave Vanilla Mode", "Vanilla Mode is off.");
        }

        foreach (var mod in installed.Where(m => set.Contains(m.ModVersionId)))
        {
            changes.Add(await PlanChangeAsync(game, mod, LifecycleAction.Enable, cancellationToken).ConfigureAwait(false));
        }

        return Seal(game, "Leave Vanilla Mode", CheckFrameworks(game, changes), HistoryKind.VanillaOff, null, false, []);
    }

    /// <summary>Plans the reverse of the last change (install, enable, disable, uninstall or Vanilla Mode).</summary>
    public async Task<LifecyclePlan> PlanUndoAsync(LifecycleGame game, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(game);
        var entry = history.LastUndoable(game.InstallationId);
        if (entry is null)
        {
            return Blocked(game, "Undo", "There is nothing to undo.");
        }

        var installed = mods.ListInstalled(game.InstallationId).Where(m => entry.ModVersionIds.Contains(m.ModVersionId)).ToList();
        async Task<List<ModChange>> All(LifecycleAction action)
        {
            var list = new List<ModChange>();
            foreach (var mod in installed)
            {
                list.Add(await PlanChangeAsync(game, mod, action, cancellationToken).ConfigureAwait(false));
            }

            return list;
        }

        return entry.Kind switch
        {
            HistoryKind.Install => Seal(game, "Undo install", await All(LifecycleAction.Uninstall).ConfigureAwait(false), null, entry.Id, null, []),
            HistoryKind.Enable => Seal(game, "Undo enable", await All(LifecycleAction.Disable).ConfigureAwait(false), null, entry.Id, null, []),
            HistoryKind.Disable => Seal(game, "Undo disable", await All(LifecycleAction.Enable).ConfigureAwait(false), null, entry.Id, null, []),
            HistoryKind.VanillaOn => Seal(game, "Undo Vanilla Mode", await All(LifecycleAction.Enable).ConfigureAwait(false), null, entry.Id, false, []),
            HistoryKind.VanillaOff => Seal(game, "Undo leaving Vanilla Mode", await All(LifecycleAction.Disable).ConfigureAwait(false), null, entry.Id, true, []),
            HistoryKind.Switch when entry.ModVersionIds.Count == 2 => await UndoSwitchAsync(game, entry, cancellationToken).ConfigureAwait(false),
            _ => Seal(game, "Undo uninstall", [], null, entry.Id, null, entry.Snapshots),
        };
    }

    private async Task<LifecyclePlan> UndoSwitchAsync(LifecycleGame game, HistoryEntry entry, CancellationToken cancellationToken)
    {
        var plan = await PlanSwitchAsync(game, entry.ModVersionIds[1], entry.ModVersionIds[0], cancellationToken).ConfigureAwait(false);
        return plan with { Title = "Undo version switch (roll back)", Records = null, UndoesEntryId = entry.Id };
    }

    public async Task<LifecyclePlan> PlanSwitchAsync(LifecycleGame game, long fromVersionId, long toVersionId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(game);
        var installed = mods.ListInstalled(game.InstallationId);
        var from = installed.FirstOrDefault(m => m.ModVersionId == fromVersionId);
        var to = installed.FirstOrDefault(m => m.ModVersionId == toVersionId);
        if (from is null || to is null || from.ModId != to.ModId || fromVersionId == toVersionId)
        {
            return Blocked(game, "Switch version", "Both versions must belong to the same installed mod.");
        }

        var title = $"Switch {from.Name} from {from.VersionLabel ?? "this version"} to {to.VersionLabel ?? "the other version"}";
        if (from.Pinned)
        {
            return Blocked(game, title, $"{from.Name} {from.VersionLabel} is pinned. Unpin it to switch versions.");
        }

        if (!from.Enabled || to.Enabled)
        {
            return Blocked(game, title, "Switch from the enabled version to a disabled one.");
        }

        var disable = await PlanChangeAsync(game, from, LifecycleAction.Disable, cancellationToken).ConfigureAwait(false);

        // The new version's exact plan can only be made once the old files are gone; it is rebuilt and re-checked then.
        ModChange enable;
        try
        {
            if (Role(game, mods.GetFiles(to.ModVersionId)).IsCode && !game.FrameworksAllowed)
            {
                throw new InvalidOperationException(CodeNotAllowed);
            }

            var (staging, files) = await StageAsync(to.ModVersionId, mods.GetFiles(to.ModVersionId), cancellationToken).ConfigureAwait(false);
            var notes = files.Select(f => "Add  " + f.RelativePath).Append("If this version cannot be enabled, the previous version is put back.").ToList();
            enable = new ModChange(to, LifecycleAction.Enable, null, staging, null, null, notes) { Files = files };
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            enable = Refused(to, LifecycleAction.Enable, Describe(ex));
        }

        var plan = Seal(game, title, [disable, enable], HistoryKind.Switch, null, null, []);
        if (!disable.CanApply || !enable.CanApply)
        {
            plan = plan with { Blockers = [.. plan.Blockers, "Both steps must be possible to switch versions."] };
        }

        return plan with { IsSwitch = true };
    }

    /// <summary>Gives a plan up without applying it: removes its temporary staging copies.</summary>
    public void Discard(LifecyclePlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        foreach (var change in plan.Changes)
        {
            if (change.Staging is not null)
            {
                stager.Discard(change.Staging);
            }
        }
    }

    // ───────────────────────────── Applying ─────────────────────────────

    public async Task<LifecycleResult> ApplyAsync(LifecyclePlan plan, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(plan);
        if (!plan.CanApply)
        {
            throw new InvalidOperationException("This plan cannot be applied: " + string.Join(" ", plan.Blockers));
        }

        var game = plan.Game;
        var outcomes = new List<ModOutcome>();
        var succeeded = new List<long>();
        var snapshots = new List<UninstalledSnapshot>();
        var stopped = false;

        // In a bulk run each mod's plan is rebuilt right before it runs, so it reflects the mods already changed in the
        // same run (for example two mods sharing one file: the first only releases ownership, the last removes it).
        // A single change runs exactly the plan that was shown.
        var bulk = plan.Changes.Count(c => c.CanApply) > 1;

        try
        {
            foreach (var planned in plan.Changes.Where(c => c.CanApply))
            {
                var change = planned;
                if (stopped)
                {
                    outcomes.Add(new ModOutcome(change.Mod.Name, false, "Not attempted because an earlier change stopped the run."));
                    continue;
                }

                try
                {
                    if (bulk)
                    {
                        change = Rebuild(game, change);
                    }

                    var message = await ApplyChangeAsync(game, change, snapshots, cancellationToken).ConfigureAwait(false);
                    succeeded.Add(change.Mod.ModVersionId);
                    outcomes.Add(new ModOutcome(change.Mod.Name, true, message));
                }
                catch (Exception ex) when (IsExpected(ex))
                {
                    outcomes.Add(new ModOutcome(change.Mod.Name, false, Describe(ex)));
                    stopped = StopsRun(ex);
                    if (plan.IsSwitch && change.Action == LifecycleAction.Enable && succeeded.Count == 1)
                    {
                        outcomes.Add(await RollBackSwitchAsync(game, plan.Changes[0].Mod, cancellationToken).ConfigureAwait(false));
                    }
                    else if (plan.IsSwitch)
                    {
                        stopped = true; // Never enable the new version while the old one could not be disabled.
                    }
                }
            }

            foreach (var snapshot in plan.Restores)
            {
                if (stopped)
                {
                    outcomes.Add(new ModOutcome(snapshot.ModName, false, "Not attempted because an earlier change stopped the run."));
                    continue;
                }

                try
                {
                    var (versionId, message) = await RestoreUninstalledAsync(game, snapshot, cancellationToken).ConfigureAwait(false);
                    succeeded.Add(versionId);
                    outcomes.Add(new ModOutcome(snapshot.ModName, true, message));
                }
                catch (Exception ex) when (IsExpected(ex))
                {
                    outcomes.Add(new ModOutcome(snapshot.ModName, false, Describe(ex)));
                    stopped = StopsRun(ex);
                }
            }
        }
        finally
        {
            Discard(plan);
        }

        if (plan.Records is { } kind && succeeded.Count > 0 && (!plan.IsSwitch || succeeded.Count == 2))
        {
            history.Record(game.InstallationId, kind, succeeded, snapshots);
        }

        if (plan.VanillaAfter == true)
        {
            history.SetVanillaSet(game.InstallationId, succeeded);
        }
        else if (plan.VanillaAfter == false && outcomes.All(o => o.Succeeded))
        {
            history.SetVanillaSet(game.InstallationId, null);
        }

        if (plan.UndoesEntryId is { } undone && outcomes.All(o => o.Succeeded))
        {
            history.MarkUndone(undone);
        }

        return new LifecycleResult(outcomes, stopped);
    }

    private async Task<string> ApplyChangeAsync(LifecycleGame game, ModChange change, List<UninstalledSnapshot> snapshots, CancellationToken cancellationToken)
    {
        var id = change.Mod.ModVersionId;
        switch (change.Action)
        {
            case LifecycleAction.Disable:
                coordinator.Execute(change.Plan!, cancellationToken);
                mods.SetEnabled(game.InstallationId, id, false);
                return "Disabled. Its files were removed from the game; shared files stay while another mod uses them.";

            case LifecycleAction.Enable:
                coordinator.Execute(change.Plan!, cancellationToken);
                mods.SetEnabled(game.InstallationId, id, true);
                return "Enabled from the library copy.";

            case LifecycleAction.Uninstall:
                if (change.Plan is { Steps.Count: > 0 } plan)
                {
                    coordinator.Execute(plan, cancellationToken);
                }

                try
                {
                    snapshots.Add(mods.RemoveInstalled(game.InstallationId, id));
                }
                catch (InvalidOperationException) when (change.Plan is { Steps.Count: > 0 })
                {
                    mods.SetEnabled(game.InstallationId, id, false); // Files are gone; keep the record honest.
                    throw;
                }

                return "Uninstalled. The archive is still in the library.";

            case LifecycleAction.Reinstall:
                coordinator.Execute(change.Plan!, cancellationToken);
                mods.SetEnabled(game.InstallationId, id, false);
                try
                {
                    await DeployFromLibraryAsync(game, id, mods.GetFiles(id), cancellationToken).ConfigureAwait(false);
                }
                catch (Exception ex) when (IsExpected(ex))
                {
                    throw new InvalidOperationException("Its files were removed, but deploying them again failed, so the mod is now disabled. " + Describe(ex), ex);
                }

                mods.SetEnabled(game.InstallationId, id, true);
                return "Reinstalled from the library copy.";

            default: // Repair
                var result = coordinator.Execute(change.Plan!, cancellationToken);
                return string.Create(System.Globalization.CultureInfo.CurrentCulture,
                    $"Repaired {change.Plan!.FilesRestored} file(s). Changed copies were kept in backup transaction {result.TransactionId}.");
        }
    }

    private async Task<(long VersionId, string Message)> RestoreUninstalledAsync(LifecycleGame game, UninstalledSnapshot snapshot, CancellationToken cancellationToken)
    {
        var files = snapshot.Files.Select(f => new TargetFile(f.TargetRelativePath, f.TargetRelativePath, f.Sha256, f.SizeBytes)).ToList();
        var registration = mods.RegisterPending(game.InstallationId, snapshot.ModName, snapshot.Archive, snapshot.OriginalFileName, files);
        mods.MarkInstalled(game.InstallationId, registration.ModVersionId);
        mods.SetEnabled(game.InstallationId, registration.ModVersionId, false);
        if (snapshot.Source is { } source)
        {
            links?.Link(registration.ModVersionId, source, snapshot.VersionLabel);
        }

        if (!snapshot.WasEnabled)
        {
            return (registration.ModVersionId, "Registered again (disabled, as before).");
        }

        try
        {
            await DeployFromLibraryAsync(game, registration.ModVersionId, mods.GetFiles(registration.ModVersionId), cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            throw new InvalidOperationException("Registered again, but its files could not be deployed, so it is disabled. " + Describe(ex), ex);
        }

        mods.SetEnabled(game.InstallationId, registration.ModVersionId, true);
        return (registration.ModVersionId, "Installed again from the library copy.");
    }

    private async Task DeployFromLibraryAsync(LifecycleGame game, long versionId, IReadOnlyList<ModFileRecord> files, CancellationToken cancellationToken)
    {
        RequireVerified(game);
        var (staging, deployment) = await StageAsync(versionId, files, cancellationToken).ConfigureAwait(false);
        try
        {
            if (Role(game, files).IsCode && !game.FrameworksAllowed)
            {
                throw new InvalidOperationException(CodeNotAllowed);
            }

            var plan = coordinator.PlanInstall(game.Target, Root(game, files), deployment);
            coordinator.Execute(plan, cancellationToken);
        }
        finally
        {
            stager.Discard(staging);
        }
    }

    private async Task<ModOutcome> RollBackSwitchAsync(LifecycleGame game, InstalledMod previous, CancellationToken cancellationToken)
    {
        try
        {
            await DeployFromLibraryAsync(game, previous.ModVersionId, mods.GetFiles(previous.ModVersionId), cancellationToken).ConfigureAwait(false);
            mods.SetEnabled(game.InstallationId, previous.ModVersionId, true);
            return new ModOutcome(previous.Name, true, "Rolled back: the previous version was put back.");
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            return new ModOutcome(previous.Name, false, "Rolling back also failed, so this mod is now disabled. " + Describe(ex));
        }
    }

    // ───────────────────────────── Helpers ─────────────────────────────

    private ModChange Rebuild(LifecycleGame game, ModChange change)
    {
        if (change.Plan is null && !(change.Action == LifecycleAction.Enable && change.Files.Count > 0))
        {
            return change;
        }

        var root = Root(game, mods.GetFiles(change.Mod.ModVersionId));
        var plan = change.Action switch
        {
            LifecycleAction.Enable => coordinator.PlanInstall(game.Target, root, change.Files),
            LifecycleAction.Repair => coordinator.PlanRepair(game.Target, root, change.Files),
            _ => coordinator.PlanUninstall(game.Target, root, mods.GetFiles(change.Mod.ModVersionId).Select(f => f.ModFileId).ToList()),
        };
        return change with { Plan = plan };
    }

    private async Task<ModChange> PlanChangeAsync(LifecycleGame game, InstalledMod mod, LifecycleAction action, CancellationToken cancellationToken)
    {
        var files = mods.GetFiles(mod.ModVersionId);
        var ids = files.Select(f => f.ModFileId).ToList();
        var root = Root(game, files);
        StagingResult? staging = null;
        if (action is LifecycleAction.Enable or LifecycleAction.Reinstall or LifecycleAction.Repair && Role(game, files).IsCode && !game.FrameworksAllowed)
        {
            return Refused(mod, action, CodeNotAllowed);
        }

        try
        {
            switch (action)
            {
                case LifecycleAction.Disable:
                    return mod.Enabled
                        ? Change(mod, action, coordinator.PlanUninstall(game.Target, root, ids), null, [])
                        : Skipped(mod, action, "Already disabled.");

                case LifecycleAction.Enable:
                    if (mod.Enabled)
                    {
                        return Skipped(mod, action, "Already enabled.");
                    }

                    (staging, var enableFiles) = await StageAsync(mod.ModVersionId, files, cancellationToken).ConfigureAwait(false);
                    return Change(mod, action, coordinator.PlanInstall(game.Target, root, enableFiles), staging, []) with { Files = enableFiles };

                case LifecycleAction.Uninstall:
                    return Change(mod, action,
                        mod.Enabled ? coordinator.PlanUninstall(game.Target, root, ids) : null,
                        null, ["The archive stays in the library, so this can be undone."]);

                case LifecycleAction.Reinstall:
                    return mod.Enabled
                        ? Change(mod, action, coordinator.PlanUninstall(game.Target, root, ids), null,
                            ["After these files are removed, they are deployed again from the verified library copy."])
                        : Refused(mod, action, "Reinstall needs an enabled mod. Enable it instead.");

                default: // Repair
                    if (!mod.Enabled)
                    {
                        return Skipped(mod, action, "Disabled mods have no files in the game to repair.");
                    }

                    var damaged = Check(game, mod, files).Where(c => c.Health != FileHealth.Ok).ToList();
                    if (damaged.Count == 0)
                    {
                        return Skipped(mod, action, "All files are as installed.");
                    }

                    (staging, var repairFiles) = await StageAsync(mod.ModVersionId, damaged.Select(d => d.File).ToList(), cancellationToken).ConfigureAwait(false);
                    var notes = damaged.Select(d => d.Health == FileHealth.Missing
                        ? $"{d.File.TargetRelativePath}: missing; it will be put back."
                        : $"{d.File.TargetRelativePath}: changed outside ObsidianMM. The changed copy will be backed up, then replaced with the installed version.").ToList();
                    return Change(mod, action, coordinator.PlanRepair(game.Target, root, repairFiles), staging, notes) with { Files = repairFiles };
            }
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            if (staging is not null)
            {
                stager.Discard(staging);
            }

            return Refused(mod, action, Describe(ex));
        }
    }

    private static IEnumerable<FileCheck> Check(LifecycleGame game, InstalledMod mod, IReadOnlyList<ModFileRecord> files)
    {
        foreach (var file in files)
        {
            var target = SafeFiles.ResolveTarget(game.GameRoot, Root(game, files), file.TargetRelativePath);
            var current = SafeFiles.Sha256OrNull(target);
            var health = current is null ? FileHealth.Missing : current == file.Sha256 ? FileHealth.Ok : FileHealth.Changed;
            yield return new FileCheck(mod.ModVersionId, mod.Name, file, health);
        }
    }

    private async Task<(StagingResult Staging, List<DeploymentFile> Files)> StageAsync(long versionId, IReadOnlyList<ModFileRecord> files, CancellationToken cancellationToken)
    {
        var archive = mods.GetArchive(versionId);
        if (library.Verify(archive, cancellationToken) != ArchiveIntegrity.Verified)
        {
            throw new DeploymentRefusedException(RefusalReason.SourceChanged,
                "The library copy of this mod is missing or changed, so its files cannot be deployed again.");
        }

        var path = Path.Combine(paths.LibraryRoot, archive.RelativePath.Replace('/', Path.DirectorySeparatorChar));
        var staging = await stager.StageAsync(path, cancellationToken).ConfigureAwait(false);
        try
        {
            var deployment = files.Select(f =>
            {
                var staged = staging.Files.FirstOrDefault(s => s.Sha256 == f.Sha256 && s.SizeBytes == f.SizeBytes)
                    ?? throw new DeploymentRefusedException(RefusalReason.SourceChanged, "The library copy no longer contains this file.", f.TargetRelativePath);
                return new DeploymentFile(f.TargetRelativePath,
                    Path.Combine(staging.Directory, staged.RelativePath.Replace('\\', Path.DirectorySeparatorChar)), f.Sha256, f.SizeBytes, f.ModFileId);
            }).ToList();
            return (staging, deployment);
        }
        catch
        {
            stager.Discard(staging);
            throw;
        }
    }

    private static LifecyclePlan Seal(LifecycleGame game, string title, List<ModChange> changes, HistoryKind? kind, long? undoes, bool? vanillaAfter,
        IReadOnlyList<UninstalledSnapshot> restores)
    {
        var blockers = new List<string>();
        var changesGame = changes.Any(c => c.CanApply && (c.Plan is { Steps.Count: > 0 } || c.Action is LifecycleAction.Reinstall || c.Files.Count > 0))
            || restores.Any(r => r.WasEnabled);
        if (changesGame && !game.Profile.IsVerified)
        {
            blockers.Add($"{game.Profile.DisplayName} has not been verified on this PC and game build yet (run the verification check on My Mods), so ObsidianMM will not change its game folder.");
        }

        if (changes.FirstOrDefault(c => c.Refusal is not null && c.Refusal.StartsWith(RecoveryPrefix, StringComparison.Ordinal)) is { } recovery)
        {
            blockers.Add(recovery.Refusal!);
        }

        return new LifecyclePlan(game, title, changes, blockers, kind, undoes, vanillaAfter, restores);
    }

    private const string RecoveryPrefix = "A previous change to this game was interrupted";

    private static LifecyclePlan Blocked(LifecycleGame game, string title, string reason) =>
        new(game, title, [], [reason], null, null, null, []);

    private static ModChange Change(InstalledMod mod, LifecycleAction action, DeploymentPlan? plan, StagingResult? staging, IReadOnlyList<string> notes) =>
        new(mod, action, plan, staging, null, null, notes);

    private static ModChange Skipped(InstalledMod mod, LifecycleAction action, string reason) => new(mod, action, null, null, null, reason, []);

    private static ModChange Refused(InstalledMod mod, LifecycleAction action, string reason) => new(mod, action, null, null, reason, null, []);

    private const string CodeNotAllowed =
        "This mod contains code the game runs. Frameworks and code mods need the framework folder check on this game build: run the verification check on My Mods (again).";

    private static string Root(LifecycleGame game, IEnumerable<ModFileRecord> files) => DeployRoots.For(game.Profile, files.Select(f => f.TargetRelativePath));

    private static FrameworkRole Role(LifecycleGame game, IEnumerable<ModFileRecord> files) => DeployRoots.Role(game.Profile, files.Select(f => f.TargetRelativePath));

    /// <summary>
    /// Frameworks and the mods that need them (Phase 15). Orders the run so frameworks are enabled before their mods and
    /// disabled after them, refuses enabling a mod whose framework would not be enabled, and refuses disabling or
    /// uninstalling a framework while mods that need it stay enabled. Pure planning; nothing is changed.
    /// </summary>
    private List<ModChange> CheckFrameworks(LifecycleGame game, List<ModChange> changes)
    {
        if (game.Profile.Frameworks.Count == 0)
        {
            return changes;
        }

        var installed = mods.ListInstalled(game.InstallationId);
        var roles = installed.ToDictionary(m => m.ModVersionId, m => Role(game, mods.GetFiles(m.ModVersionId)));
        if (!roles.Values.Any(r => r.IsCode))
        {
            return changes;
        }

        static bool Removes(ModChange c) => c.CanApply && c.Action is LifecycleAction.Disable or LifecycleAction.Uninstall && c.Mod.Enabled;
        static bool Adds(ModChange c) => c.CanApply && c.Action == LifecycleAction.Enable && !c.Mod.Enabled;

        HashSet<long> EnabledAfter() => installed.Where(m => m.Enabled).Select(m => m.ModVersionId)
            .Concat(changes.Where(Adds).Select(c => c.Mod.ModVersionId))
            .Except(changes.Where(Removes).Select(c => c.Mod.ModVersionId))
            .ToHashSet();

        bool Provided(HashSet<long> enabled, FrameworkProfile framework) =>
            enabled.Any(id => roles.TryGetValue(id, out var r) && r.Provides?.Id == framework.Id);

        // 1. A mod cannot be enabled unless its framework is enabled (now or earlier in the same run).
        var after = EnabledAfter();
        changes = changes.Select(c => Adds(c) && roles.GetValueOrDefault(c.Mod.ModVersionId)?.Requires is { } needed && !Provided(after, needed)
            ? c with { Refusal = $"Needs {needed.DisplayName}, which is not enabled. Enable {needed.DisplayName} first.", Plan = null }
            : c).ToList();

        // 2. A framework cannot be removed while mods that need it stay enabled.
        after = EnabledAfter();
        changes = changes.Select(c =>
        {
            if (!Removes(c) || roles.GetValueOrDefault(c.Mod.ModVersionId)?.Provides is not { } framework || Provided(after, framework))
            {
                return c;
            }

            var dependents = installed.Where(m => after.Contains(m.ModVersionId) && roles[m.ModVersionId].Requires?.Id == framework.Id).Select(m => m.Name).ToList();
            return dependents.Count == 0
                ? c
                : c with { Refusal = $"{string.Join(", ", dependents)} need{(dependents.Count == 1 ? "s" : string.Empty)} {framework.DisplayName}. Disable {(dependents.Count == 1 ? "it" : "them")} first.", Plan = null };
        }).ToList();

        // 3. Order: frameworks are enabled first and removed last.
        int Order(ModChange c) => roles.GetValueOrDefault(c.Mod.ModVersionId) switch
        {
            { Provides: not null } => Removes(c) ? 2 : 0,
            { Requires: not null } => Removes(c) ? 0 : 2,
            _ => 1,
        };
        return changes.OrderBy(Order).ToList();
    }

    private static void RequireVerified(LifecycleGame game)
    {
        if (!game.Profile.IsVerified)
        {
            throw new InvalidOperationException($"{game.Profile.DisplayName} has not been verified on this PC and game build yet.");
        }
    }

    private static bool IsExpected(Exception ex) =>
        ex is DeploymentRefusedException or DeploymentFailedException or ArchiveRejectedException
            or InvalidOperationException or IOException or UnauthorizedAccessException;

    private static bool StopsRun(Exception ex) => ex switch
    {
        DeploymentRefusedException r => r.Reason is RefusalReason.GameRunning or RefusalReason.RecoveryPending or RefusalReason.Busy,
        DeploymentFailedException f => !f.RolledBack,
        OperationCanceledException => true,
        _ => false,
    };

    private static string Describe(Exception ex) => ex switch
    {
        DeploymentRefusedException { RelativePath: { } path } r => $"{path}: {r.Message}",
        _ => ex.Message,
    };
}
