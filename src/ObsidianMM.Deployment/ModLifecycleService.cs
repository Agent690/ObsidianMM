using System.Globalization;
using ObsidianMM.Core.Archives;
using ObsidianMM.Core.Classification;
using ObsidianMM.Core.Deployment;
using ObsidianMM.Core.Games;
using ObsidianMM.Core.Installation;
using ObsidianMM.Core.Lifecycle;
using ObsidianMM.Core.Profiles;
using ObsidianMM.Core.Storage;
using ObsidianMM.Core.Updates;
namespace ObsidianMM.Deployment;

/// <summary>
/// Enable, disable, uninstall, reinstall, repair, bulk changes, Vanilla Mode and undo (Phase 10, SMART_MOD_ENGINE.md).
/// Disable keeps the registration and archive; uninstall removes the registration and keeps the archive. Files shared
/// with another mod stay until their last owner leaves. Repair never silently overwrites: a changed file is shown in
/// the plan and backed up before it is replaced. Vanilla Mode only disables mods ObsidianMM manages.
/// </summary>
public sealed partial class ModLifecycleService(
    IContentLibrary library,
    IArchiveStager stager,
    DeploymentCoordinator coordinator,
    IModRepository mods,
    ILifecycleHistory history,
    StoragePaths paths,
    IProviderLinkStore? links = null,
    IModRelationStore? relationStore = null,
    IProfileStore? profiles = null) : IModLifecycle
{
    public IReadOnlyList<InstalledMod> ListInstalled(LifecycleGame game)
    {
        ArgumentNullException.ThrowIfNull(game);
        return mods.ListInstalled(game.InstallationId);
    }

    public IReadOnlyList<ModFileRecord> ListFiles(long modVersionId) => mods.GetFiles(modVersionId);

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

        changes = CheckDependencies(game, changes);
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

            return Seal(game, "Turn on Vanilla Mode", CheckDependencies(game, changes), HistoryKind.VanillaOn, null, true, []);
        }

        if (set is null)
        {
            return Blocked(game, "Leave Vanilla Mode", "Vanilla Mode is off.");
        }

        foreach (var mod in installed.Where(m => set.Contains(m.ModVersionId)))
        {
            changes.Add(await PlanChangeAsync(game, mod, LifecycleAction.Enable, cancellationToken).ConfigureAwait(false));
        }

        return Seal(game, "Leave Vanilla Mode", CheckDependencies(game, changes), HistoryKind.VanillaOff, null, false, []);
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
            HistoryKind.Profile when entry.ModVersionIds.Count == 2 => await UndoProfileSwitchAsync(game, entry, cancellationToken).ConfigureAwait(false),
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
            if (CodeRefusal(game, mods.GetFiles(to.ModVersionId)) is { } refusal)
            {
                throw new InvalidOperationException(refusal);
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
        var needsReview = false;

        // In a bulk run each mod's plan is rebuilt right before it runs, so it reflects the mods already changed in the
        // same run (for example two mods sharing one file: the first only releases ownership, the last removes it).
        // The rebuilt plan must still match the preview apart from such effects, or that change is refused and the run
        // stops (PreviewDifference). A single change runs exactly the plan that was shown.
        var bulk = plan.Changes.Count(c => c.CanApply) > 1;
        var touched = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        try
        {
            foreach (var planned in plan.Changes.Where(c => c.CanApply))
            {
                var change = planned;
                if (stopped)
                {
                    outcomes.Add(NotAttempted(change.Mod.Name));
                    continue;
                }

                try
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (bulk)
                    {
                        var rebuilt = Rebuild(game, change);
                        if (PreviewDifference(change, rebuilt.Plan, touched) is { } difference)
                        {
                            throw new PreviewMismatchException(
                                $"Not changed: {difference}. Something changed after the preview, so preview this again.");
                        }

                        change = rebuilt;
                    }

                    var message = await ApplyChangeAsync(game, change, snapshots, cancellationToken).ConfigureAwait(false);
                    if (change.Plan is { } done)
                    {
                        touched.UnionWith(done.Steps.Select(s => s.RelativePath));
                    }
                    succeeded.Add(change.Mod.ModVersionId);
                    outcomes.Add(new ModOutcome(change.Mod.Name, true, message));
                }
                catch (Exception ex) when (IsExpected(ex) || ex is OperationCanceledException)
                {
                    outcomes.Add(new ModOutcome(change.Mod.Name, false, Describe(ex)));
                    stopped = StopsRun(ex);
                    needsReview |= NeedsReview(ex);
                    if (plan.IsSwitch && change.Action == LifecycleAction.Enable && succeeded.Count == 1)
                    {
                        // Putting the old version back must finish even if the run was cancelled.
                        outcomes.Add(await RollBackSwitchAsync(game, plan.Changes[0].Mod, CancellationToken.None).ConfigureAwait(false));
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
                    outcomes.Add(NotAttempted(snapshot.ModName));
                    continue;
                }

                try
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var (versionId, message) = await RestoreUninstalledAsync(game, snapshot, cancellationToken).ConfigureAwait(false);
                    succeeded.Add(versionId);
                    outcomes.Add(new ModOutcome(snapshot.ModName, true, message));
                }
                catch (Exception ex) when (IsExpected(ex) || ex is OperationCanceledException)
                {
                    outcomes.Add(new ModOutcome(snapshot.ModName, false, Describe(ex)));
                    stopped = StopsRun(ex);
                    needsReview |= NeedsReview(ex);
                }
            }
        }
        finally
        {
            Discard(plan);
        }

        string? undo = null;
        if (plan.ProfileSwitch is { } profileSwitch && profiles is not null)
        {
            // The old profile keeps its choices; the new one becomes active with what is actually deployed now.
            var actual = mods.ListInstalled(game.InstallationId).ToDictionary(m => m.ModVersionId, m => m.Enabled);
            profiles.CompleteSwitch(game.InstallationId, profileSwitch.FromProfileId, profileSwitch.ToProfileId, profileSwitch.FromWanted, actual, profileSwitch.ReturnProfileId);
            if (plan.UndoesEntryId is null)
            {
                history.Record(game.InstallationId, HistoryKind.Profile, [profileSwitch.FromProfileId, profileSwitch.ToProfileId], []);
                undo = "Undo switches back to the previous profile.";
            }
        }
        else if (plan.Records is { } kind && succeeded.Count > 0 && (!plan.IsSwitch || succeeded.Count == 2))
        {
            history.Record(game.InstallationId, kind, succeeded, snapshots);
            undo = succeeded.Count == 1 ? "Undo restores it." : string.Create(CultureInfo.InvariantCulture, $"Undo restores all {succeeded.Count}.");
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

        return new LifecycleResult(outcomes, stopped) { Summary = Summarize(plan, outcomes, needsReview, undo) };
    }

    private static ModOutcome NotAttempted(string modName) =>
        new(modName, false, "Not attempted because an earlier change stopped the run. Nothing was changed for this mod.") { NotAttempted = true };

    /// <summary>
    /// One plain statement of what a run did (S06): "3 of 5 changed; 1 failed, 1 not attempted. Undo restores all 3."
    /// A change that could not be undone locks the game until it is reviewed, so that comes before the Undo hint.
    /// </summary>
    private static string Summarize(LifecyclePlan plan, IReadOnlyList<ModOutcome> outcomes, bool needsReview, string? undo)
    {
        if (plan.IsSwitch)
        {
            return outcomes.All(o => o.Succeeded) ? "Switched." : "The version switch did not finish. The lines below say what happened to each version.";
        }

        var changed = outcomes.Count(o => o.Succeeded);
        var notTried = outcomes.Count(o => o.NotAttempted);
        var failed = outcomes.Count - changed - notTried;
        var extra = new List<string>();
        if (failed > 0)
        {
            extra.Add(string.Create(CultureInfo.InvariantCulture, $"{failed} failed"));
        }

        if (notTried > 0)
        {
            extra.Add(string.Create(CultureInfo.InvariantCulture, $"{notTried} not attempted"));
        }

        var text = string.Create(CultureInfo.InvariantCulture, $"{changed} of {outcomes.Count} changed")
            + (extra.Count > 0 ? "; " + string.Join(", ", extra) : string.Empty) + ".";
        if (needsReview)
        {
            text += " A change could not be undone and needs review in Diagnostics before mods for this game can change again.";
        }

        if (undo is not null)
        {
            text += (needsReview ? " After that, " : " ") + undo;
        }

        return text;
    }

    private static bool NeedsReview(Exception ex) =>
        ex is DeploymentFailedException { RolledBack: false } or DeploymentRefusedException { Reason: RefusalReason.RecoveryPending };

    private async Task<string> ApplyChangeAsync(LifecycleGame game, ModChange change, List<UninstalledSnapshot> snapshots, CancellationToken cancellationToken)
    {
        var id = change.Mod.ModVersionId;
        switch (change.Action)
        {
            case LifecycleAction.Disable:
                coordinator.Execute(change.Plan!, cancellationToken, new EnabledChange(id, false));
                return "Disabled. Its files were removed from the game; shared files stay while another mod uses them.";

            case LifecycleAction.Enable:
                coordinator.Execute(change.Plan!, cancellationToken, new EnabledChange(id, true));
                return "Enabled from the library copy.";

            case LifecycleAction.Uninstall:
                if (change.Plan is { Steps.Count: > 0 } plan)
                {
                    // Saved with the file removal, so a crash before the registration is removed leaves it off, not on.
                    coordinator.Execute(plan, cancellationToken, new EnabledChange(id, false));
                }

                try
                {
                    // The removal above already saved the mod as off, so Undo is told how it was before the uninstall.
                    snapshots.Add(mods.RemoveInstalled(game.InstallationId, id) with { WasEnabled = change.Mod.Enabled });
                }
                catch (InvalidOperationException) when (change.Plan is { Steps.Count: > 0 })
                {
                    mods.SetEnabled(game.InstallationId, id, false); // Files are gone; keep the record honest.
                    throw;
                }

                return "Uninstalled. The archive is still in the library.";

            case LifecycleAction.Reinstall:
                coordinator.Execute(change.Plan!, cancellationToken, new EnabledChange(id, false));
                try
                {
                    await DeployFromLibraryAsync(game, id, mods.GetFiles(id), cancellationToken, shown: change.Files, enabled: new EnabledChange(id, true)).ConfigureAwait(false);
                }
                catch (Exception ex) when (IsExpected(ex))
                {
                    throw new InvalidOperationException("Its files were removed, but deploying them again failed, so the mod is now disabled. " + Describe(ex), ex);
                }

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
        mods.RestoreDetails(game.InstallationId, registration.ModVersionId, snapshot);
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
            await DeployFromLibraryAsync(game, registration.ModVersionId, mods.GetFiles(registration.ModVersionId), cancellationToken,
                enabled: new EnabledChange(registration.ModVersionId, true)).ConfigureAwait(false);
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            throw new InvalidOperationException("Registered again, but its files could not be deployed, so it is disabled. " + Describe(ex), ex);
        }

        return (registration.ModVersionId, "Installed again from the library copy.");
    }

    /// <param name="shown">The files the preview showed (BUG-039). When given, the plan built now must put back exactly those.</param>
    /// <param name="enabled">The on/off state to save in the same commit as the files (BUG-032).</param>
    private async Task DeployFromLibraryAsync(LifecycleGame game, long versionId, IReadOnlyList<ModFileRecord> files, CancellationToken cancellationToken,
        bool rollback = false, IReadOnlyList<DeploymentFile>? shown = null, EnabledChange? enabled = null)
    {
        RequireVerified(game);
        var (staging, deployment) = await StageAsync(versionId, files, cancellationToken).ConfigureAwait(false);
        try
        {
            if (CodeRefusal(game, files, rollback) is { } refusal)
            {
                throw new InvalidOperationException(refusal);
            }

            var plan = coordinator.PlanInstall(game.Target, Root(game, files), deployment);
            if (shown is not null && DifferenceFromFiles(shown, plan) is { } difference)
            {
                throw new PreviewMismatchException($"Nothing was put back because it no longer matches what you reviewed: {difference}. Review the mod and enable it again.");
            }

            coordinator.Execute(plan, cancellationToken, enabled);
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
            await DeployFromLibraryAsync(game, previous.ModVersionId, mods.GetFiles(previous.ModVersionId), cancellationToken,
                rollback: true, enabled: new EnabledChange(previous.ModVersionId, true)).ConfigureAwait(false);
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
        if (action is LifecycleAction.Enable or LifecycleAction.Reinstall or LifecycleAction.Repair && CodeRefusal(game, files) is { } refusal)
        {
            return Refused(mod, action, refusal);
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
                    if (!mod.Enabled)
                    {
                        return Refused(mod, action, "Reinstall needs an enabled mod. Enable it instead.");
                    }

                    // BUG-039: show the files that will be put back, and keep them so the rebuilt plan can be checked against them.
                    (staging, var reinstallFiles) = await StageAsync(mod.ModVersionId, files, cancellationToken).ConfigureAwait(false);
                    var putBack = string.Join(", ", reinstallFiles.Select(f => f.RelativePath).Take(20))
                        + (reinstallFiles.Count > 20 ? $" and {reinstallFiles.Count - 20} more." : ".");
                    var reinstall = Change(mod, action, coordinator.PlanUninstall(game.Target, root, ids), staging,
                        ["After these files are removed, these files are deployed again from the verified library copy: " + putBack]);
                    return reinstall with { Files = reinstallFiles };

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

    private const string MaximumNoCode =
        "Maximum security does not allow mods that contain code, so it was not put into the game. The mod stays installed and turned off. Choose Balanced security in Settings to use it.";

    /// <summary>
    /// Why these files may not be put into the game right now, or null if they may (BUG-031). Code needs Balanced security
    /// and the framework folder check. Only adding files is checked; removing them never is. A rollback that puts back
    /// the version that was in the game a moment ago is exempt from the security level, so it can always finish.
    /// </summary>
    private static string? CodeRefusal(LifecycleGame game, IEnumerable<ModFileRecord> files, bool rollback = false)
    {
        if (!Role(game, files).IsCode)
        {
            return null;
        }

        if (game.Security == SecurityProfile.Maximum && !rollback)
        {
            return MaximumNoCode;
        }

        return game.FrameworksAllowed ? null : CodeNotAllowed;
    }

    private static FrameworkRole Role(LifecycleGame game, IEnumerable<ModFileRecord> files) => DeployRoots.Role(game.Profile, files.Select(f => f.TargetRelativePath));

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
        PreviewMismatchException => true,
        OperationCanceledException => true,
        _ => false,
    };

    private static string Describe(Exception ex) => ex switch
    {
        DeploymentRefusedException { RelativePath: { } path } r => $"{path}: {r.Message}",
        OperationCanceledException => "Cancelled before this change. Nothing was changed for this mod.",
        _ => ex.Message,
    };
}
