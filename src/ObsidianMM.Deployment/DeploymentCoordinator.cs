using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using ObsidianMM.Core.Archives;
using ObsidianMM.Core.Deployment;

namespace ObsidianMM.Deployment;

/// <summary>An installation the coordinator may change: its database id and verified game root.</summary>
public sealed record InstallationTarget(long Id, string GameRoot);

/// <summary>A deployment failed part-way and was undone in-process, or could not be fully undone.</summary>
public sealed class DeploymentFailedException(string message, bool rolledBack, Exception inner) : Exception(message, inner)
{
    /// <summary>True if the game folder was put back exactly as before; false means recovery is blocked for review.</summary>
    public bool RolledBack { get; } = rolledBack;
}

/// <summary>
/// The single writer of game files (blueprint §3, §6). Every change follows the same pipeline:
/// plan → preview → lock → confirm game closed and plan still true → journal intent → backup → write via a temporary
/// file and rename → verify → database commit → journal commit. Interrupted work is undone at the next start from the
/// journal, or the installation is locked for review if the disk no longer matches what the journal expects.
/// <para>V1 rules: never overwrite or delete files ObsidianMM did not create; never touch a managed file that changed
/// outside the app (drift); identical shared files gain owners instead of being rewritten; a file is only removed
/// when its last owner leaves.</para>
/// </summary>
public sealed class DeploymentCoordinator
{
    private readonly IDeploymentStore _store;
    private readonly DeploymentJournal _journal;
    private readonly string _backupsDirectory;
    private readonly string _locksDirectory;
    private readonly IGameRunningProbe _probe;
    private readonly IFaultInjector _faults;

    public DeploymentCoordinator(
        IDeploymentStore store,
        DeploymentJournal journal,
        string backupsDirectory,
        string locksDirectory,
        IGameRunningProbe probe,
        IFaultInjector? faults = null)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(journal);
        ArgumentException.ThrowIfNullOrWhiteSpace(backupsDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(locksDirectory);
        ArgumentNullException.ThrowIfNull(probe);
        _store = store;
        _journal = journal;
        _backupsDirectory = backupsDirectory;
        _locksDirectory = locksDirectory;
        _probe = probe;
        _faults = faults ?? NoFaults.Instance;
    }

    // ───────────────────────────── Planning (read-only) ─────────────────────────────

    public DeploymentPlan PlanInstall(InstallationTarget installation, string deployRootRelative, IReadOnlyList<DeploymentFile> files)
    {
        ArgumentNullException.ThrowIfNull(installation);
        ArgumentNullException.ThrowIfNull(files);
        EnsureNotBlocked(installation.Id);

        var steps = new List<PlannedStep>();
        var keys = new HashSet<string>(StringComparer.Ordinal);

        foreach (var file in files)
        {
            var target = SafeFiles.ResolveTarget(installation.GameRoot, deployRootRelative, file.RelativePath);
            var relative = Normalize(file.RelativePath);
            if (!keys.Add(ArchivePathRules.CollisionKey(relative)))
            {
                throw new DeploymentRefusedException(RefusalReason.UnsafeTarget, "The same target is listed twice.", relative);
            }

            if (!string.Equals(SafeFiles.Sha256OrNull(file.SourcePath), file.Sha256, StringComparison.Ordinal))
            {
                throw new DeploymentRefusedException(RefusalReason.SourceChanged, "A staged file changed or disappeared. Check the archive again.", relative);
            }

            SafeFiles.EnsurePlainFile(target);
            var owners = _store.GetOwners(installation.Id, relative);
            var current = SafeFiles.Sha256OrNull(target);

            var mine = owners.FirstOrDefault(o => o.ModFileId == file.ModFileId);
            if (mine is not null)
            {
                if (current == mine.Sha256)
                {
                    continue; // Already deployed by this mod file: nothing to do.
                }

                throw new DeploymentRefusedException(RefusalReason.ManagedDrift, "This file was changed outside ObsidianMM. Review it before continuing.", relative);
            }

            if (current is null)
            {
                if (owners.Count > 0)
                {
                    throw new DeploymentRefusedException(RefusalReason.ManagedDrift, "A file ObsidianMM installed is missing. Review it before continuing.", relative);
                }

                steps.Add(new PlannedStep(steps.Count, StepAction.Add, relative, file.SourcePath, null, file.Sha256, file.ModFileId));
            }
            else if (owners.Count == 0)
            {
                throw new DeploymentRefusedException(RefusalReason.UnmanagedCollision,
                    "A file that ObsidianMM did not install is already there. It will not be overwritten.", relative);
            }
            else if (owners.Any(o => o.Sha256 != current))
            {
                throw new DeploymentRefusedException(RefusalReason.ManagedDrift, "This file was changed outside ObsidianMM. Review it before continuing.", relative);
            }
            else if (current == file.Sha256)
            {
                steps.Add(new PlannedStep(steps.Count, StepAction.AddOwner, relative, null, current, current, file.ModFileId));
            }
            else
            {
                throw new DeploymentRefusedException(RefusalReason.ConflictingOwner,
                    "Another installed mod already provides this file with different content.", relative);
            }
        }

        return Seal(installation, deployRootRelative, PlanKind.Install, steps);
    }

    public DeploymentPlan PlanUninstall(InstallationTarget installation, string deployRootRelative, IReadOnlyCollection<long> modFileIds)
    {
        ArgumentNullException.ThrowIfNull(installation);
        ArgumentNullException.ThrowIfNull(modFileIds);
        EnsureNotBlocked(installation.Id);

        var leaving = modFileIds.ToHashSet();
        var steps = new List<PlannedStep>();
        var groups = _store.GetOwnedPaths(installation.Id, modFileIds)
            .GroupBy(p => ArchivePathRules.CollisionKey(p.RelativePath), StringComparer.Ordinal);

        foreach (var group in groups)
        {
            var relative = group.First().RelativePath;
            var target = SafeFiles.ResolveTarget(installation.GameRoot, deployRootRelative, relative);
            var owners = _store.GetOwners(installation.Id, relative);
            var leavingOwners = owners.Where(o => leaving.Contains(o.ModFileId)).ToList();
            var othersStay = owners.Any(o => !leaving.Contains(o.ModFileId));
            var current = SafeFiles.Sha256OrNull(target);

            if (othersStay || current is null)
            {
                // Another mod still needs the file, or it is already gone: only ownership changes.
                steps.AddRange(leavingOwners.Select(o => new PlannedStep(steps.Count, StepAction.RemoveOwner, relative, null, null, null, o.ModFileId)));
                Renumber(steps);
                continue;
            }

            var expected = leavingOwners[0].Sha256;
            if (current != expected)
            {
                throw new DeploymentRefusedException(RefusalReason.ManagedDrift,
                    "This file was changed outside ObsidianMM, so it will not be deleted automatically.", relative);
            }

            SafeFiles.EnsurePlainFile(target);
            steps.Add(new PlannedStep(steps.Count, StepAction.Remove, relative, null, expected, null, leavingOwners[0].ModFileId));
            steps.AddRange(leavingOwners.Skip(1).Select(o => new PlannedStep(steps.Count, StepAction.RemoveOwner, relative, null, null, null, o.ModFileId)));
            Renumber(steps);
        }

        return Seal(installation, deployRootRelative, PlanKind.Uninstall, steps);
    }

    /// <summary>
    /// Plans putting managed files back to their recorded content (missing or changed outside ObsidianMM). Each file
    /// must be owned by the given mod file with exactly that content. Files that already match are skipped.
    /// A changed file is never deleted: it is backed up before being replaced.
    /// </summary>
    public DeploymentPlan PlanRepair(InstallationTarget installation, string deployRootRelative, IReadOnlyList<DeploymentFile> files)
    {
        ArgumentNullException.ThrowIfNull(installation);
        ArgumentNullException.ThrowIfNull(files);
        EnsureNotBlocked(installation.Id);

        var steps = new List<PlannedStep>();
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var file in files)
        {
            var target = SafeFiles.ResolveTarget(installation.GameRoot, deployRootRelative, file.RelativePath);
            var relative = Normalize(file.RelativePath);
            if (!keys.Add(ArchivePathRules.CollisionKey(relative)))
            {
                continue; // Several owners of one identical file: restore it once.
            }

            if (!string.Equals(SafeFiles.Sha256OrNull(file.SourcePath), file.Sha256, StringComparison.Ordinal))
            {
                throw new DeploymentRefusedException(RefusalReason.SourceChanged, "A staged file changed or disappeared. Check the archive again.", relative);
            }

            var owners = _store.GetOwners(installation.Id, relative);
            if (!owners.Any(o => o.ModFileId == file.ModFileId && o.Sha256 == file.Sha256))
            {
                throw new DeploymentRefusedException(RefusalReason.NotOwned, "ObsidianMM does not own this file, so it will not repair it.", relative);
            }

            if (owners.Any(o => o.Sha256 != file.Sha256))
            {
                throw new DeploymentRefusedException(RefusalReason.ConflictingOwner, "Owners of this file disagree about its content. Review it first.", relative);
            }

            SafeFiles.EnsurePlainFile(target);
            var current = SafeFiles.Sha256OrNull(target);
            if (current == file.Sha256)
            {
                continue;
            }

            steps.Add(new PlannedStep(steps.Count, StepAction.Restore, relative, file.SourcePath, current, file.Sha256, file.ModFileId));
        }

        return Seal(installation, deployRootRelative, PlanKind.Repair, steps);
    }

    // ───────────────────────────── Execution ─────────────────────────────

    /// <param name="enabled">When given, the mod's new on/off state is saved in the same database commit as the files (BUG-032).</param>
    public DeploymentResult Execute(DeploymentPlan plan, CancellationToken cancellationToken = default, EnabledChange? enabled = null)
    {
        ArgumentNullException.ThrowIfNull(plan);

        using var installationLock = AcquireLock(plan.InstallationId);

        EnsureGameClosed(plan.GameRoot);

        EnsureNotBlocked(plan.InstallationId);
        Revalidate(plan);

        var tx = _store.BeginTransaction(plan.InstallationId, plan.Kind, plan.PlanHash);

        // BUG-033: transaction numbers can come back after a database restore, so this change's backups get a folder of their own.
        var run = Guid.NewGuid();
        _journal.Append(tx, new JournalRecord
        {
            Type = DeploymentJournal.Begin,
            TransactionId = tx,
            InstallationId = plan.InstallationId,
            GameRoot = plan.GameRoot,
            DeployRoot = plan.DeployRootRelative,
            PlanHash = plan.PlanHash,
        });
        _faults.Hit(FaultPoint.AfterBegin, -1);

        var added = new List<(string, FileOwner)>();
        var removed = new List<(string, long)>();

        try
        {
            foreach (var step in plan.Steps)
            {
                cancellationToken.ThrowIfCancellationRequested();
                EnsureGameClosed(plan.GameRoot);
                RunStep(plan, tx, run, step);

                switch (step.Action)
                {
                    case StepAction.Add or StepAction.AddOwner:
                        added.Add((step.RelativePath, new FileOwner(step.ModFileId, step.NewSha256!)));
                        break;
                    case StepAction.Remove or StepAction.RemoveOwner:
                        removed.Add((step.RelativePath, step.ModFileId));
                        break;
                    default:
                        break; // Restore: content changes, ownership does not.
                }
            }

            _faults.Hit(FaultPoint.BeforeDatabaseCommit, -1);
            _store.Commit(tx, plan.InstallationId, added, removed, enabled);
            _faults.Hit(FaultPoint.AfterDatabaseCommit, -1);

            _journal.Append(tx, new JournalRecord { Type = DeploymentJournal.Commit });
            _journal.Complete(tx);
        }
        catch (SimulatedCrashException)
        {
            throw; // A crash leaves everything for startup recovery, exactly like a real process death.
        }
        catch (Exception ex)
        {
            // Ownership and the committed state are durable together. Journal cleanup can be retried at startup.
            if (_store.GetState(tx) == TransactionState.Committed)
            {
                return new DeploymentResult(tx, plan.FilesWritten, plan.FilesRemoved, plan.Steps.Count);
            }

            var undone = UndoAndClose(tx);
            throw new DeploymentFailedException(
                undone
                    ? "The change failed and was undone. Your game folder is as it was before."
                    : "The change failed and could not be fully undone. Changes to this game are locked until you review it in Diagnostics.",
                undone,
                ex);
        }

        return new DeploymentResult(tx, plan.FilesWritten, plan.FilesRemoved, plan.Steps.Count);
    }

    private void RunStep(DeploymentPlan plan, long tx, Guid run, PlannedStep step)
    {
        var target = SafeFiles.ResolveTarget(plan.GameRoot, plan.DeployRootRelative, step.RelativePath);

        switch (step.Action)
        {
            case StepAction.Add:
                _journal.Append(tx, Intent(step, pre: null, post: step.NewSha256, backup: null));
                _faults.Hit(FaultPoint.AfterIntent, step.Seq);

                // From here to the verified rename, every folder from the game root to the target is held open so it
                // cannot be swapped for a junction (RISK-001). The path re-check below stays as a second layer.
                using (SafeFiles.HoldFolders(plan.GameRoot, Path.GetDirectoryName(target)!, createMissing: true))
                {
                    _faults.Hit(FaultPoint.BeforeWrite, step.Seq);
                    EnsureGameClosed(plan.GameRoot);
                    var temp = WriteTemporary(step, target, tx);
                    _faults.Hit(FaultPoint.AfterTempWrite, step.Seq);

                    SafeFiles.EnsureNoLinksOnPath(plan.GameRoot, Path.GetDirectoryName(target)!);
                    EnsureGameClosed(plan.GameRoot);
                    SafeFiles.EnsurePlainFile(temp);
                    File.Move(temp, target, overwrite: false);
                    _faults.Hit(FaultPoint.AfterMove, step.Seq);

                    if (SafeFiles.Sha256OrNull(target) != step.NewSha256)
                    {
                        throw new IOException($"{step.RelativePath} did not verify after writing.");
                    }
                }

                break;

            case StepAction.Remove:
                var backup = BackupPathFor(tx, run, step.Seq);
                Directory.CreateDirectory(Path.GetDirectoryName(backup)!);
                SafeFiles.CopyVerified(target, backup, step.ExpectedSha256!);
                _faults.Hit(FaultPoint.AfterBackup, step.Seq);

                _journal.Append(tx, Intent(step, pre: step.ExpectedSha256, post: null, backup: backup));
                _faults.Hit(FaultPoint.AfterIntent, step.Seq);

                using (SafeFiles.HoldFolders(plan.GameRoot, Path.GetDirectoryName(target)!))
                {
                    SafeFiles.EnsurePlainFile(target);
                    if (SafeFiles.Sha256OrNull(target) != step.ExpectedSha256)
                    {
                        throw new IOException($"{step.RelativePath} changed while the uninstall was running.");
                    }

                    EnsureGameClosed(plan.GameRoot);
                    File.Delete(target);
                }

                _faults.Hit(FaultPoint.AfterMove, step.Seq);
                break;

            case StepAction.Restore:
                string? restoreBackup = null;
                if (step.ExpectedSha256 is not null)
                {
                    // The changed copy is kept, never discarded.
                    restoreBackup = BackupPathFor(tx, run, step.Seq);
                    Directory.CreateDirectory(Path.GetDirectoryName(restoreBackup)!);
                    SafeFiles.CopyVerified(target, restoreBackup, step.ExpectedSha256);
                    _faults.Hit(FaultPoint.AfterBackup, step.Seq);
                }

                _journal.Append(tx, Intent(step, pre: step.ExpectedSha256, post: step.NewSha256, backup: restoreBackup));
                _faults.Hit(FaultPoint.AfterIntent, step.Seq);

                using (SafeFiles.HoldFolders(plan.GameRoot, Path.GetDirectoryName(target)!, createMissing: true))
                {
                    _faults.Hit(FaultPoint.BeforeWrite, step.Seq);
                    EnsureGameClosed(plan.GameRoot);
                    var restoreTemp = WriteTemporary(step, target, tx);
                    _faults.Hit(FaultPoint.AfterTempWrite, step.Seq);

                    SafeFiles.EnsureNoLinksOnPath(plan.GameRoot, Path.GetDirectoryName(target)!);
                    SafeFiles.EnsurePlainFile(target);
                    if (SafeFiles.Sha256OrNull(target) != step.ExpectedSha256)
                    {
                        throw new IOException($"{step.RelativePath} changed while the repair was running.");
                    }

                    EnsureGameClosed(plan.GameRoot);
                    SafeFiles.EnsurePlainFile(restoreTemp);
                    File.Move(restoreTemp, target, overwrite: step.ExpectedSha256 is not null);
                    _faults.Hit(FaultPoint.AfterMove, step.Seq);

                    if (SafeFiles.Sha256OrNull(target) != step.NewSha256)
                    {
                        throw new IOException($"{step.RelativePath} did not verify after repair.");
                    }
                }

                break;

            default:
                _journal.Append(tx, Intent(step, pre: step.ExpectedSha256, post: step.NewSha256, backup: null));
                _faults.Hit(FaultPoint.AfterIntent, step.Seq);
                break;
        }

        _journal.Append(tx, new JournalRecord { Type = DeploymentJournal.DoneType, Seq = step.Seq });
        _faults.Hit(FaultPoint.AfterDone, step.Seq);
    }

    // ───────────────────────────── Recovery ─────────────────────────────

    /// <summary>
    /// Run at startup before anything else touches game folders. Committed work is finalised; anything else is undone
    /// from the journal. If the disk no longer matches the journal, the installation is blocked for review instead of guessed at.
    /// Safe to run repeatedly, including after a crash during recovery.
    /// </summary>
    public RecoveryReport Recover() => Recover(installationId: null);

    public RecoveryReport Recover(long? installationId)
    {
        int rolledBack = 0, rolledForward = 0, blocked = 0;
        var problems = new List<string>();

        foreach (var orphan in installationId is null ? _store.GetRunningTransactionIds() : [])
        {
            // BUG-029: a change still running in another window holds its game's lock. Leave it alone.
            var orphanGame = _store.GetInstallationId(orphan);
            using var orphanLock = orphanGame is { } game ? TryAcquireLock(game) : null;
            if (orphanGame is not null && orphanLock is null)
            {
                problems.Add(BusyElsewhere(orphan));
                continue;
            }

            var path = _journal.PathFor(orphan);
            if (!File.Exists(path))
            {
                // Crashed after the database row was created but before anything was journaled: nothing on disk changed.
                _store.SetState(orphan, TransactionState.RolledBack);
                rolledBack++;
                continue;
            }

            var contents = _journal.Inspect(path);
            if (contents.State is not null)
            {
                continue; // Handled below.
            }

            if (contents.ReadableRecords == 0 && contents.DamagedRecords == 0)
            {
                // Only a torn or damaged "begin" line. It is flushed before any change, so nothing on disk changed (BUG-004).
                _store.SetState(orphan, TransactionState.RolledBack);
                _journal.Complete(orphan);
                rolledBack++;
            }
            else
            {
                _store.SetState(orphan, TransactionState.RecoveryBlocked);
                blocked++;
                problems.Add($"An interrupted change (#{orphan}) has a damaged journal: its first record cannot be read, so ObsidianMM cannot tell which files it changed. Nothing was undone; review it in Diagnostics.");
            }
        }

        foreach (var state in _journal.ReadPending())
        {
            if (installationId is not null && state.Begin.InstallationId != installationId)
            {
                continue;
            }

            var tx = state.Begin.TransactionId!.Value;
            using var installationLock = TryAcquireLock(state.Begin.InstallationId!.Value);
            if (installationLock is null)
            {
                problems.Add(BusyElsewhere(tx)); // BUG-029: recovered later, once that window lets go.
                continue;
            }

            // BUG-033: after a database restore, number N may belong to a different change. The database's word counts only
            // when it recorded the same plan; otherwise this journal is a change that database never committed.
            // A journal without a plan hash (written before hashes were journaled) keeps the earlier behaviour.
            var sameChange = state.Begin.PlanHash is null || _store.GetPlanHash(tx) == state.Begin.PlanHash;
            if (sameChange && _store.GetState(tx) == TransactionState.Committed)
            {
                if (state.Terminal != DeploymentJournal.Commit)
                {
                    _journal.Append(tx, new JournalRecord { Type = DeploymentJournal.Commit, Note = "Recovered: database had committed." });
                }

                _journal.Complete(tx);
                rolledForward++;
                continue;
            }

            if (state.Terminal == DeploymentJournal.RolledBack)
            {
                // The undo already finished. A crash may have interrupted the database update or journal move.
                // Never replay an already finished undo, including when the game is running.
                if (state.DamagedRecords == 0)
                {
                    SetStateIf(sameChange, tx, TransactionState.RolledBack);
                    _journal.Complete(tx);
                    rolledBack++;
                }
                else
                {
                    SetStateIf(sameChange, tx, TransactionState.RecoveryBlocked);
                    blocked++;
                    problems.Add($"The rollback journal for change #{tx} is damaged. Review it in Diagnostics.");
                }

                continue;
            }

            var issues = UndoSafely(state);
            if (state.DamagedRecords > 0)
            {
                // Steps after the damage were undone where they could be read, but unreadable ones may still be on disk (BUG-002).
                issues.Add($"The journal of an interrupted change (#{tx}) is damaged ({state.DamagedRecords} unreadable record(s)), so some of its steps may not have been undone. Review it in Diagnostics.");
            }

            if (issues.Count == 0)
            {
                _journal.Append(tx, new JournalRecord { Type = DeploymentJournal.RolledBack });
                SetStateIf(sameChange, tx, TransactionState.RolledBack);
                _journal.Complete(tx);
                rolledBack++;
            }
            else
            {
                if (state.Terminal != DeploymentJournal.Blocked)
                {
                    _journal.Append(tx, new JournalRecord { Type = DeploymentJournal.Blocked, Note = string.Join(" | ", issues) });
                }

                SetStateIf(sameChange, tx, TransactionState.RecoveryBlocked);
                blocked++;
                problems.AddRange(issues);
            }
        }

        return new RecoveryReport(rolledBack, rolledForward, blocked, problems);
    }

    /// <summary>Records a recovery outcome in the database only when the database's transaction is this journal's change (BUG-033).</summary>
    private void SetStateIf(bool sameChange, long tx, TransactionState state)
    {
        if (sameChange)
        {
            _store.SetState(tx, state);
        }
    }

    private bool UndoAndClose(long tx)
    {
        var state = _journal.Read(_journal.PathFor(tx));
        var issues = state is null ? new List<string>() : UndoSafely(state);
        if (state is { DamagedRecords: > 0 })
        {
            issues.Add("The journal is damaged. Review the interrupted change in Diagnostics.");
        }
        if (issues.Count == 0)
        {
            _journal.Append(tx, new JournalRecord { Type = DeploymentJournal.RolledBack });
            _store.SetState(tx, TransactionState.RolledBack);
            _journal.Complete(tx);
            return true;
        }

        _journal.Append(tx, new JournalRecord { Type = DeploymentJournal.Blocked, Note = string.Join(" | ", issues) });
        _store.SetState(tx, TransactionState.RecoveryBlocked);
        return false;
    }

    private List<string> UndoSafely(JournalState state)
    {
        try
        {
            return Undo(state);
        }
        catch (Exception ex) when (ex is DeploymentRefusedException or IOException or UnauthorizedAccessException)
        {
            return [ex.Message];
        }
    }

    /// <summary>Reverses journaled steps, newest first, checking the disk before every action. Returns problems that block recovery.</summary>
    private List<string> Undo(JournalState state)
    {
        var issues = new List<string>();
        var root = state.Begin.GameRoot!;
        var deployRoot = state.Begin.DeployRoot!;
        var tx = state.Begin.TransactionId!.Value;

        EnsureGameClosed(root);
        foreach (var intent in state.Intents.OrderByDescending(i => i.Seq))
        {
            _faults.Hit(FaultPoint.DuringRecovery, intent.Seq!.Value);
            EnsureGameClosed(root);
            var relative = intent.RelativePath!;
            string target;
            FolderHold? hold;
            try
            {
                target = SafeFiles.ResolveTarget(root, deployRoot, relative);

                // Hold the folders while undoing, like the forward step (RISK-001). A missing folder means nothing of
                // ours is in it; the Remove undo below recreates it.
                var parent = Path.GetDirectoryName(target)!;
                hold = Directory.Exists(parent) ? SafeFiles.HoldFolders(root, parent) : null;
            }
            catch (Exception ex) when (ex is DeploymentRefusedException or IOException)
            {
                issues.Add($"{relative}: {ex.Message}");
                continue;
            }

            using var held = hold;

            // Temporary files whose names were journaled but which never got a "written" record (CQA-03, D-022): missing,
            // partial or complete, none was moved into place, so a plain file with that name is removed. A link is not.
            state.TemporaryFiles.TryGetValue(intent.Seq.Value, out var completeId);
            foreach (var plannedId in state.PlannedTemporaryFiles.GetValueOrDefault(intent.Seq.Value, []))
            {
                var planned = TempPathFor(target, plannedId);
                if (plannedId != completeId && File.Exists(planned))
                {
                    SafeFiles.EnsurePlainFile(planned);
                    EnsureGameClosed(root);
                    File.Delete(planned);
                }
            }

            var current = SafeFiles.Sha256OrNull(target);
            if (state.TemporaryFiles.TryGetValue(intent.Seq.Value, out var temporaryId))
            {
                var written = TempPathFor(target, temporaryId);
                if (File.Exists(written))
                {
                    SafeFiles.EnsurePlainFile(written);
                    if (SafeFiles.Sha256OrNull(written) != intent.PostSha256)
                    {
                        issues.Add($"{relative}: a temporary file changed and was left in place.");
                        continue;
                    }

                    if (current != intent.PreSha256)
                    {
                        issues.Add($"{relative}: the target changed before the temporary file was moved. Both files were left in place.");
                        continue;
                    }

                    EnsureGameClosed(root);
                    File.Delete(written);
                }
            }

            switch (intent.Action)
            {
                case StepAction.Add:
                    if (current is null)
                    {
                        break; // The new file never landed.
                    }

                    if (current == intent.PostSha256
                        && (state.TemporaryFiles.ContainsKey(intent.Seq.Value) || state.Done.Contains(intent.Seq.Value)))
                    {
                        SafeFiles.EnsurePlainFile(target);
                        EnsureGameClosed(root);
                        File.Delete(target);
                    }
                    else
                    {
                        issues.Add($"{relative} was changed by something else after ObsidianMM wrote it; it was left in place.");
                    }

                    break;

                case StepAction.Remove:
                    if (current == intent.PreSha256)
                    {
                        break; // Never deleted.
                    }

                    if (current is not null)
                    {
                        issues.Add($"{relative} was replaced by something else; the original was kept in the backup.");
                        break;
                    }

                    var backup = intent.BackupPath;
                    if (backup is null || SafeFiles.Sha256OrNull(backup) != intent.PreSha256)
                    {
                        issues.Add($"{relative}: the backup is missing or damaged, so the original cannot be restored automatically.");
                        break;
                    }

                    RestoreBackup(tx, intent.Seq.Value, root, target, backup, intent.PreSha256!, overwrite: false);
                    break;

                case StepAction.Restore:
                    if (current == intent.PreSha256)
                    {
                        break; // The repaired file never landed.
                    }

                    if (current != intent.PostSha256
                        || (!state.TemporaryFiles.ContainsKey(intent.Seq.Value) && !state.Done.Contains(intent.Seq.Value)))
                    {
                        issues.Add($"{relative} was changed by something else during the repair; it was left in place.");
                        break;
                    }

                    if (intent.PreSha256 is null)
                    {
                        SafeFiles.EnsurePlainFile(target);
                        EnsureGameClosed(root);
                        File.Delete(target); // It was missing before the repair.
                        break;
                    }

                    if (intent.BackupPath is null || SafeFiles.Sha256OrNull(intent.BackupPath) != intent.PreSha256)
                    {
                        issues.Add($"{relative}: the backup of the changed file is missing or damaged; the repaired file was left in place.");
                        break;
                    }

                    SafeFiles.EnsurePlainFile(target);
                    RestoreBackup(tx, intent.Seq.Value, root, target, intent.BackupPath, intent.PreSha256, overwrite: true);
                    break;
            }
        }

        return issues;
    }

    // ───────────────────────────── Helpers ─────────────────────────────

    private void Revalidate(DeploymentPlan plan)
    {
        if (Hash(plan.InstallationId, plan.GameRoot, plan.DeployRootRelative, plan.Kind, plan.Steps) != plan.PlanHash)
        {
            throw new DeploymentRefusedException(RefusalReason.StalePlan, "The plan was altered after it was previewed.");
        }

        foreach (var step in plan.Steps)
        {
            var target = SafeFiles.ResolveTarget(plan.GameRoot, plan.DeployRootRelative, step.RelativePath);
            SafeFiles.EnsurePlainFile(target);
            var current = SafeFiles.Sha256OrNull(target);
            var owners = _store.GetOwners(plan.InstallationId, step.RelativePath);

            var ok = step.Action switch
            {
                StepAction.Add => current is null && owners.Count == 0
                    && SafeFiles.Sha256OrNull(step.SourcePath!) == step.NewSha256,
                StepAction.AddOwner => current == step.NewSha256 && owners.Count > 0 && owners.All(o => o.Sha256 == current),
                StepAction.Remove => current == step.ExpectedSha256 && owners.Any(o => o.ModFileId == step.ModFileId),
                StepAction.RemoveOwner => owners.Any(o => o.ModFileId == step.ModFileId),
                StepAction.Restore => current == step.ExpectedSha256
                    && owners.Any(o => o.ModFileId == step.ModFileId && o.Sha256 == step.NewSha256)
                    && SafeFiles.Sha256OrNull(step.SourcePath!) == step.NewSha256,
                _ => false,
            };

            if (!ok)
            {
                throw new DeploymentRefusedException(RefusalReason.StalePlan,
                    "Files changed since the preview. Nothing was changed; please review the plan again.", step.RelativePath);
            }
        }
    }

    private void EnsureNotBlocked(long installationId)
    {
        if (_store.HasBlockedTransactions(installationId))
        {
            throw new DeploymentRefusedException(RefusalReason.RecoveryPending,
                "A previous change to this game was interrupted and needs review in Diagnostics before anything else can change.");
        }
    }

    private static string BusyElsewhere(long transactionId) =>
        $"Change #{transactionId} is being made by another ObsidianMM window, so it was left alone. It is checked again the next time ObsidianMM starts.";

    /// <summary>Like <see cref="AcquireLock"/>, but returns null instead of refusing when the game is busy.</summary>
    private FileStream? TryAcquireLock(long installationId)
    {
        try
        {
            return AcquireLock(installationId);
        }
        catch (DeploymentRefusedException refused) when (refused.Reason == RefusalReason.Busy)
        {
            return null;
        }
    }

    private FileStream AcquireLock(long installationId)
    {
        Directory.CreateDirectory(_locksDirectory);
        var path = Path.Combine(_locksDirectory, installationId.ToString(CultureInfo.InvariantCulture) + ".lock");
        try
        {
            return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
        catch (IOException ex)
        {
            throw new DeploymentRefusedException(RefusalReason.Busy, $"Another change to this game is already in progress ({ex.Message}).");
        }
    }

    private DeploymentPlan Seal(InstallationTarget installation, string deployRoot, PlanKind kind, List<PlannedStep> steps)
    {
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(installation.GameRoot));
        return new DeploymentPlan(installation.Id, root, deployRoot, kind, steps, Hash(installation.Id, root, deployRoot, kind, steps));
    }

    internal static string Hash(long installationId, string root, string deployRoot, PlanKind kind, IReadOnlyList<PlannedStep> steps)
    {
        var sb = new StringBuilder();
        sb.Append(CultureInfo.InvariantCulture, $"v1|{installationId}|{root}|{deployRoot}|{kind}\n");
        foreach (var s in steps)
        {
            sb.Append(CultureInfo.InvariantCulture, $"{s.Seq}|{s.Action}|{s.RelativePath}|{s.SourcePath}|{s.ExpectedSha256}|{s.NewSha256}|{s.ModFileId}\n");
        }

        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString())));
    }

    private static void Renumber(List<PlannedStep> steps)
    {
        for (var i = 0; i < steps.Count; i++)
        {
            if (steps[i].Seq != i)
            {
                steps[i] = steps[i] with { Seq = i };
            }
        }
    }

    private static string Normalize(string relative) =>
        ArchivePathRules.Normalize(relative, out var reason)
        ?? throw new DeploymentRefusedException(RefusalReason.UnsafeTarget, $"Unsafe target path: {reason}", relative);

    private static JournalRecord Intent(PlannedStep step, string? pre, string? post, string? backup) => new()
    {
        Type = DeploymentJournal.Intent,
        Seq = step.Seq,
        Action = step.Action,
        RelativePath = step.RelativePath,
        PreSha256 = pre,
        PostSha256 = post,
        BackupPath = backup,
    };

    private void EnsureGameClosed(string root)
    {
        if (_probe.IsRunning(root))
        {
            throw new DeploymentRefusedException(RefusalReason.GameRunning, "Close the game before changing mods or retrying recovery.");
        }
    }

    private string WriteTemporary(PlannedStep step, string target, long transactionId)
    {
        // The name is journaled before the copy (CQA-03, D-022): a crash during or right after the copy then leaves a file
        // recovery knows is ours. "temporary-written" still follows the verified copy; only then may it be moved into place.
        var id = Guid.NewGuid();
        var path = TempPathFor(target, id);
        _journal.Append(transactionId, new JournalRecord { Type = DeploymentJournal.TemporaryPlanned, Seq = step.Seq, TemporaryId = id });
        _faults.Hit(FaultPoint.AfterTempPlanned, step.Seq);
        SafeFiles.CopyVerified(step.SourcePath!, path, step.NewSha256!);
        _faults.Hit(FaultPoint.AfterTempCopy, step.Seq);
        try
        {
            _journal.Append(transactionId, new JournalRecord { Type = DeploymentJournal.TemporaryWritten, Seq = step.Seq, TemporaryId = id });
            return path;
        }
        catch
        {
            File.Delete(path);
            throw;
        }
    }

    private void RestoreBackup(long transactionId, int seq, string root, string target, string backup, string hash, bool overwrite)
    {
        var parent = Path.GetDirectoryName(target)!;
        using var hold = SafeFiles.HoldFolders(root, parent, createMissing: true);
        var id = Guid.NewGuid();
        var temporary = TempPathFor(target, id);

        // Journaled first, like the forward step (CQA-03): a crash here leaves a file the next recovery removes.
        _journal.Append(transactionId, new JournalRecord { Type = DeploymentJournal.TemporaryPlanned, Seq = seq, TemporaryId = id });
        SafeFiles.CopyVerified(backup, temporary, hash);
        _faults.Hit(FaultPoint.AfterTempCopy, seq);
        try
        {
            EnsureGameClosed(root);
            File.Move(temporary, target, overwrite);
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    private static string TempPathFor(string target, Guid id) =>
        Path.Combine(Path.GetDirectoryName(target)!, $".omm-{id:N}.tmp");

    /// <summary>
    /// A backup path no other change can have, even one with the same transaction number from before a database restore
    /// (BUG-033). Undo reads the full path from the journal, so older <c>tx-NNNNNNNNNN</c> folders stay readable.
    /// </summary>
    private string BackupPathFor(long tx, Guid run, int seq) =>
        Path.Combine(_backupsDirectory, string.Create(CultureInfo.InvariantCulture, $"tx-{tx:D10}-{run:N}"), string.Create(CultureInfo.InvariantCulture, $"{seq:D5}.bak"));
}
