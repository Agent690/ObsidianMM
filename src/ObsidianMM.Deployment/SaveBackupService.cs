using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ObsidianMM.Core.Deployment;
using ObsidianMM.Core.Diagnostics;
using ObsidianMM.Core.Games;
using ObsidianMM.Core.Storage;

namespace ObsidianMM.Deployment;

/// <summary>Save snapshots as the UI sees them (Phase 17).</summary>
public interface ISaveBackups
{
    IReadOnlyList<SaveRoot> Roots(KnownInstallation installation);

    IReadOnlyList<SaveSnapshot> List(KnownInstallation installation);

    /// <summary>Size of the current save folders, for space estimates.</summary>
    long CurrentBytes(KnownInstallation installation);

    Task<SaveSnapshot> CreateAsync(KnownInstallation installation, string label, SnapshotKind kind, CancellationToken cancellationToken);

    Task<SaveRestorePreview> PreviewRestoreAsync(KnownInstallation installation, long snapshotId, CancellationToken cancellationToken);

    Task<SaveRestoreResult> RestoreAsync(KnownInstallation installation, SaveRestorePreview approved, CancellationToken cancellationToken);

    /// <summary>
    /// Finishes a restore that was interrupted (the app closed or crashed part-way). Returns null when nothing was
    /// interrupted; otherwise what happened, including where the previous saves are. Run at startup (S02, BUG-001).
    /// </summary>
    SaveRestoreResult? ResumeInterrupted(KnownInstallation installation);

    void SetPinned(long snapshotId, bool pinned);

    /// <summary>Deletes an unpinned snapshot. Pinned snapshots must be unpinned first.</summary>
    void Delete(long snapshotId);

    bool BackupBeforeLaunch { get; set; }

    int KeepUnpinned { get; }
}

/// <summary>
/// Save snapshots (BLUEPRINT §10): the game must be closed; every save location that exists is copied with a SHA-256 per
/// file into a private temporary folder, checked against the source and the copy, and only then published with one atomic
/// rename. Old unpinned snapshots are removed only after a new one is verified. Restoring shows exactly what changes,
/// verifies the snapshot first, takes a snapshot of the current saves, refuses unknown paths and a running game, writes
/// each file through a temporary file, and verifies the result. An interrupted restore keeps its original plan and pre-restore snapshot.
/// </summary>
public sealed class SaveBackupService : ISaveBackups
{
    public const string ManifestName = "manifest.json";
    public const string ManifestFormat = "obsidianmm-save-snapshot";
    public const int MaxFiles = 20_000;
    public const long MaxBytes = 8L * 1024 * 1024 * 1024;
    private const long SpaceMargin = 64L * 1024 * 1024;

    private readonly ISaveSnapshotStore _store;
    private readonly StoragePaths _paths;
    private readonly IGameRunningProbe _probe;
    private readonly Func<string, GameProfile?> _findProfile;
    private readonly string _localAppData;
    private readonly IAppLog? _log;
    private readonly TimeProvider _time;
    private readonly Func<string, long> _freeSpace;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly IFaultInjector _faults;

    public SaveBackupService(ISaveSnapshotStore store, StoragePaths paths, IGameRunningProbe probe, Func<string, GameProfile?> findProfile, string localAppData,
        IAppLog? log = null, TimeProvider? time = null, Func<string, long>? freeSpace = null, int keepUnpinned = 10, IFaultInjector? faults = null)
    {
        _faults = faults ?? NoFaults.Instance;
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _paths = paths ?? throw new ArgumentNullException(nameof(paths));
        _probe = probe ?? throw new ArgumentNullException(nameof(probe));
        _findProfile = findProfile ?? throw new ArgumentNullException(nameof(findProfile));
        _localAppData = localAppData;
        _log = log;
        _time = time ?? TimeProvider.System;
        _freeSpace = freeSpace ?? (path => new DriveInfo(Path.GetPathRoot(Path.GetFullPath(path))!).AvailableFreeSpace);
        KeepUnpinned = keepUnpinned;
    }

    public int KeepUnpinned { get; }

    public bool BackupBeforeLaunch
    {
        get => _store.BackupBeforeLaunch;
        set => _store.BackupBeforeLaunch = value;
    }

    public IReadOnlyList<SaveRoot> Roots(KnownInstallation installation)
    {
        ArgumentNullException.ThrowIfNull(installation);
        return _findProfile(installation.AdapterId) is { } profile ? SaveRoots.Resolve(profile, installation.RootPath, _localAppData) : [];
    }

    public IReadOnlyList<SaveSnapshot> List(KnownInstallation installation)
    {
        ArgumentNullException.ThrowIfNull(installation);
        return _store.List(installation.Id);
    }

    public long CurrentBytes(KnownInstallation installation)
    {
        try
        {
            return Roots(installation).Where(r => r.Exists).SelectMany(r => Enumerate(r)).Sum(f => f.Info.Length);
        }
        catch (SaveBackupException)
        {
            return 0;
        }
    }

    public void SetPinned(long snapshotId, bool pinned)
    {
        using var operation = AcquireSaveLock();
        _store.SetPinned(snapshotId, pinned);
    }

    public void Delete(long snapshotId)
    {
        using var operation = AcquireSaveLock();
        var snapshot = _store.Get(snapshotId) ?? throw new SaveBackupException("This snapshot no longer exists.");
        if (snapshot.Pinned)
        {
            throw new SaveBackupException("This snapshot is pinned. Unpin it first.");
        }

        var pending = ReadPendingRestore(snapshot.InstallationId);
        if (pending is not null && (snapshotId == pending.SnapshotId || snapshotId == pending.BeforeId))
        {
            throw new SaveBackupException("This snapshot is needed for an interrupted restore and cannot be deleted.");
        }

        try
        {
            Remove(snapshot);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new SaveBackupException("The save snapshot could not be deleted: " + ex.Message);
        }
        _log.Info("saves", $"Deleted save snapshot \"{snapshot.Label}\" ({snapshot.FolderName}).");
    }

    // ───────────────────────────── Snapshot ─────────────────────────────

    public async Task<SaveSnapshot> CreateAsync(KnownInstallation installation, string label, SnapshotKind kind, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(installation);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await Task.Run(() =>
            {
                using var operation = AcquireSaveLock();
                // Never back up half-restored saves: finish an interrupted restore first, or refuse (BUG-001).
                if (Resume(installation) is { Succeeded: false } unfinished)
                {
                    throw new SaveBackupException("No new backup was made. " + unfinished.Message);
                }

                return Create(installation, label, kind, null, cancellationToken);
            }, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    private SaveSnapshot Create(KnownInstallation installation, string label, SnapshotKind kind, long? protect, CancellationToken cancellationToken)
    {
        if (_probe.IsRunning(installation.RootPath))
        {
            throw new SaveBackupException("Close the game first: saves are only backed up while the game is not running.");
        }

        var roots = Roots(installation);
        if (roots.Count == 0)
        {
            throw new SaveBackupException("ObsidianMM does not know where this game keeps its saves.");
        }

        var sources = roots.Where(r => r.Exists).SelectMany(r => Enumerate(r).Select(f => (Root: r, f.Relative, f.Info))).ToList();
        if (sources.Count == 0)
        {
            throw new SaveBackupException("No save files were found in: " + string.Join("; ", roots.Select(r => r.Path)) + ".");
        }

        var total = sources.Sum(s => s.Info.Length);
        if (sources.Count > MaxFiles || total > MaxBytes)
        {
            throw new SaveBackupException(string.Create(CultureInfo.CurrentCulture,
                $"The save folders are too large to back up ({sources.Count} files, {total / 1024 / 1024} MB; the limit is {MaxFiles} files and {MaxBytes / 1024 / 1024 / 1024} GB)."));
        }

        var folder = InstallationFolder(installation.Id);
        Directory.CreateDirectory(folder);
        if (_freeSpace(folder) < total + SpaceMargin)
        {
            throw new SaveBackupException(string.Create(CultureInfo.CurrentCulture, $"Not enough free space for a save snapshot ({total / 1024 / 1024} MB needed)."));
        }

        var now = _time.GetUtcNow();
        var temp = Path.Combine(folder, ".tmp-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(temp);
            var entries = new List<SaveFileEntry>();
            foreach (var (root, relative, info) in sources)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var (size, time) = (info.Length, info.LastWriteTimeUtc);
                var target = Path.Combine(temp, root.Key, relative);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                var hash = CopyWithHash(info.FullName, target);
                info.Refresh();
                if (info.Length != size || info.LastWriteTimeUtc != time)
                {
                    throw new SaveBackupException($"A save file changed while it was being copied ({relative}). Nothing was saved; try again with the game closed.");
                }

                entries.Add(new SaveFileEntry(root.Key, relative.Replace(Path.DirectorySeparatorChar, '\\'), size, hash));
            }

            // Check every copy against what was read before publishing anything.
            foreach (var entry in entries)
            {
                var copy = Path.Combine(temp, entry.RootKey, entry.RelativePath.Replace('\\', Path.DirectorySeparatorChar));
                if (new FileInfo(copy).Length != entry.SizeBytes || Hash(copy) != entry.Sha256)
                {
                    throw new SaveBackupException("A copied save file did not verify. Nothing was saved.");
                }
            }

            File.WriteAllText(Path.Combine(temp, ManifestName), WriteManifest(now, entries), new UTF8Encoding(false));
            var name = string.Create(CultureInfo.InvariantCulture, $"{now:yyyyMMdd-HHmmss-fff}-{Guid.NewGuid().ToString("N")[..6]}");
            var final = Path.Combine(folder, name);
            Directory.Move(temp, final);

            SaveSnapshot snapshot;
            try
            {
                snapshot = _store.Add(installation.Id, now, Clean(label), kind, entries.Count, total, name);
            }
            catch
            {
                Directory.Delete(final, recursive: true);
                throw;
            }

            _log.Info("saves", string.Create(CultureInfo.InvariantCulture, $"Save snapshot \"{snapshot.Label}\" ({kind}): {entries.Count} file(s), {total} bytes, verified."));
            ApplyRetention(installation.Id, snapshot.Id, protect);
            return snapshot;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _log.Error("saves", "Save snapshot failed.", ex);
            throw new SaveBackupException("The saves could not be backed up: " + ex.Message);
        }
        finally
        {
            if (Directory.Exists(temp))
            {
                Directory.Delete(temp, recursive: true);
            }
        }
    }

    /// <summary>Only after a new snapshot is verified: remove the oldest unpinned snapshots beyond the limit.</summary>
    private void ApplyRetention(long installationId, long keepId, long? protect)
    {
        foreach (var old in _store.List(installationId).Where(s => !s.Pinned && s.Id != keepId).Skip(KeepUnpinned - 1).Where(s => s.Id != protect))
        {
            Remove(old);
            _log.Info("saves", $"Removed old save snapshot \"{old.Label}\" ({old.FolderName}) to keep the newest {KeepUnpinned}.");
        }
    }

    // ───────────────────────────── Restore ─────────────────────────────

    public async Task<SaveRestorePreview> PreviewRestoreAsync(KnownInstallation installation, long snapshotId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(installation);
        return await Task.Run(() =>
        {
            using var operation = AcquireSaveLock();
            return Preview(installation, snapshotId, cancellationToken, ReadPendingRestore(installation.Id)).Preview;
        }, cancellationToken).ConfigureAwait(false);
    }

    private (SaveRestorePreview Preview, List<(SaveFileEntry Entry, string Source, string Target)> Files, List<RemoveTarget> RemoveTargets, List<RestoreChange> Changes) Preview(
        KnownInstallation installation, long snapshotId, CancellationToken cancellationToken, RestoreMarker? pending = null)
    {
        var snapshot = _store.Get(snapshotId) ?? throw new SaveBackupException("This snapshot no longer exists.");
        if (snapshot.InstallationId != installation.Id)
        {
            throw new SaveBackupException("This snapshot belongs to another game.");
        }

        if (pending is not null && snapshotId != pending.BeforeId)
        {
            return (new SaveRestorePreview(snapshot, [], [], [],
                ["An interrupted restore still needs attention. Review Diagnostics or restore its pre-restore snapshot from Backups."], []),
                [], [], []);
        }

        var problems = new List<string>();
        var notes = new List<string>();
        var files = new List<(SaveFileEntry, string, string)>();
        var replaced = new List<string>();
        var added = new List<string>();
        var removed = new List<string>();
        var removeTargets = new List<RemoveTarget>();
        var changes = new List<RestoreChange>();
        if (_probe.IsRunning(installation.RootPath))
        {
            problems.Add("Close the game first: saves are never restored while the game is running.");
        }

        var folder = Path.Combine(InstallationFolder(installation.Id), snapshot.FolderName);
        IReadOnlyList<SaveFileEntry> entries;
        try
        {
            entries = ReadManifest(Path.Combine(folder, ManifestName));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or SaveBackupException
            or InvalidOperationException or KeyNotFoundException or FormatException)
        {
            problems.Add("The snapshot is damaged or incomplete, so it cannot be restored: " + ex.Message);
            return (new SaveRestorePreview(snapshot, [], [], [], problems, notes), [], [], []);
        }

        var roots = Roots(installation).ToDictionary(r => r.Key, StringComparer.Ordinal);
        foreach (var entry in entries)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!roots.TryGetValue(entry.RootKey, out var root))
            {
                problems.Add($"The snapshot has files for an unknown save location \"{entry.RootKey}\".");
                continue;
            }

            var target = SaveRoots.SafeTarget(root.Path, entry.RelativePath);
            var source = SaveRoots.SafeTarget(Path.Combine(folder, entry.RootKey), entry.RelativePath);
            if (target is null || source is null)
            {
                problems.Add($"The snapshot lists a path outside the save folder, so it will not be restored: {entry.RelativePath}");
                continue;
            }

            if (!File.Exists(source) || new FileInfo(source).Length != entry.SizeBytes || Hash(source) != entry.Sha256)
            {
                problems.Add($"The snapshot copy of {entry.RelativePath} is missing or changed, so the snapshot cannot be restored exactly.");
                continue;
            }

            files.Add((entry, source, target));
            var beforeHash = SafeFiles.Sha256OrNull(target);
            changes.Add(new RestoreChange(target, beforeHash, entry.Sha256, TemporaryId: null));
            if (beforeHash is null)
            {
                added.Add(Display(root, entry.RelativePath));
            }
            else if (beforeHash != entry.Sha256)
            {
                replaced.Add(Display(root, entry.RelativePath));
            }
        }

        // Files in a covered save location that the snapshot does not have are removed (they are in the pre-restore snapshot).
        foreach (var key in entries.Select(e => e.RootKey).Distinct(StringComparer.Ordinal))
        {
            if (!roots.TryGetValue(key, out var root) || !root.Exists)
            {
                continue;
            }

            try
            {
                var wanted = entries.Where(e => e.RootKey == key).Select(e => e.RelativePath).ToHashSet(StringComparer.OrdinalIgnoreCase);
                foreach (var (relative, info) in Enumerate(root))
                {
                    if (!wanted.Contains(relative.Replace(Path.DirectorySeparatorChar, '\\')))
                    {
                        var display = Display(root, relative);
                        var beforeHash = Hash(info.FullName);
                        removed.Add(display);
                        removeTargets.Add(new RemoveTarget(info.FullName, display));
                        changes.Add(new RestoreChange(info.FullName, beforeHash, AfterHash: null, TemporaryId: null));
                    }
                }
            }
            catch (SaveBackupException ex)
            {
                problems.Add(ex.Message);
            }
        }

        foreach (var root in roots.Values.Where(r => r.Exists && !entries.Any(e => e.RootKey == r.Key)))
        {
            notes.Add($"{root.Description} is not in this snapshot and is left unchanged.");
        }

        if (pending is not null)
        {
            var targets = changes.Select(change => change.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var coveredRoots = entries.Select(entry => entry.RootKey).Distinct().Where(roots.ContainsKey)
                .Select(key => Path.TrimEndingDirectorySeparator(roots[key].Path) + Path.DirectorySeparatorChar).ToArray();
            if (pending.Changes!.Any(change => change.BeforeHash != change.AfterHash && !targets.Contains(change.Path)
                && (change.BeforeHash is not null || !coveredRoots.Any(root => change.Path.StartsWith(root, StringComparison.OrdinalIgnoreCase)))))
            {
                problems.Add("The pre-restore snapshot does not cover every save location affected by the interrupted restore. The recovery record will be kept.");
            }
        }

        if (problems.Count == 0)
        {
            notes.Add(pending is null
                ? "Your current saves are backed up first, so this restore can be undone from the list."
                : "This restores the saves from before the interrupted operation. The partly restored saves will not be backed up.");
        }

        if (installation.Source == DetectionSource.Steam)
        {
            notes.Add("If Steam Cloud is on for this game, Steam may sync over the restored saves when the game next starts. Check the game's Steam Cloud setting first.");
        }

        var preview = new SaveRestorePreview(snapshot, replaced, added, removed, problems, notes)
        {
            ResolvesPendingRestore = pending is not null,
            ApprovalFingerprint = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(
                new { Changes = changes.OrderBy(change => change.Path, StringComparer.Ordinal), Pending = pending }))),
        };
        return (preview, files, removeTargets, changes);
    }

    public async Task<SaveRestoreResult> RestoreAsync(KnownInstallation installation, SaveRestorePreview approved, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(installation);
        ArgumentNullException.ThrowIfNull(approved);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await Task.Run(() => Restore(installation, approved, cancellationToken), cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    private SaveRestoreResult Restore(KnownInstallation installation, SaveRestorePreview approved, CancellationToken cancellationToken)
    {
        using var operation = AcquireSaveLock();
        var pending = ReadPendingRestore(installation.Id);
        var snapshotId = approved.Snapshot.Id;
        var (preview, files, removeTargets, plannedChanges) = Preview(installation, snapshotId, cancellationToken, pending);
        if (!preview.CanRestore)
        {
            return new SaveRestoreResult(false, "Not restored: " + string.Join(" ", preview.Problems), null);
        }

        if (approved.Snapshot.InstallationId != installation.Id || !approved.CanRestore || approved.ApprovalFingerprint is null
            || !string.Equals(approved.ApprovalFingerprint, preview.ApprovalFingerprint, StringComparison.Ordinal))
        {
            return new SaveRestoreResult(false, "The save files or snapshot changed. Preview the restore again before confirming.", null);
        }

        var changes = plannedChanges.Select(change => change.AfterHash is null
            ? change
            : change with { TemporaryId = Guid.NewGuid() }).ToArray();

        if (preview.ChangesNothing)
        {
            if (pending is not null)
            {
                CheckPlan(installation, files, removeTargets, changes, recovering: false);
                ClearMarker(installation.Id);
                return new SaveRestoreResult(true, "Your saves already match the pre-restore snapshot. The interrupted restore was closed.", null);
            }

            return new SaveRestoreResult(true, "Your saves already match this snapshot. Nothing was changed.", null);
        }

        // A verified copy of the current saves first. If that fails, nothing is touched.
        SaveSnapshot? before = null;
        if (pending is null && Roots(installation).Any(r => r.Exists && Directory.EnumerateFileSystemEntries(r.Path).Any()))
        {
            try
            {
                before = Create(installation, $"Before restoring \"{preview.Snapshot.Label}\"", SnapshotKind.BeforeRestore, snapshotId, cancellationToken);
            }
            catch (SaveBackupException ex)
            {
                return new SaveRestoreResult(false, "Not restored, because the current saves could not be backed up first: " + ex.Message, null);
            }
        }

        // From here until the saves are verified, a marker records the restore. If the app stops part-way, the next start
        // finishes it from the verified snapshot (BUG-001). The marker is only removed once this method has an outcome.
        WriteMarker(installation.Id, new RestoreMarker(snapshotId, preview.Snapshot.Label, before?.Id, before?.Label, changes),
            replace: pending is not null);
        _faults.Hit(FaultPoint.AfterBegin, -1);

        try
        {
            CheckPlan(installation, files, removeTargets, changes, recovering: false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SaveBackupException or DeploymentRefusedException)
        {
            if (pending is null)
            {
                ClearMarker(installation.Id);
            }
            else
            {
                WriteMarker(installation.Id, pending, replace: true);
            }

            return new SaveRestoreResult(false, "No saves were changed. " + ex.Message, before);
        }

        try
        {
            Write(installation, files, removeTargets, changes);
            ClearMarker(installation.Id);
            _log.Info("saves", $"Restored save snapshot \"{preview.Snapshot.Label}\": {preview.Replaced.Count} replaced, {preview.Added.Count} added, {preview.Removed.Count} removed.");
            return new SaveRestoreResult(true, string.Create(CultureInfo.CurrentCulture,
                $"Restored \"{preview.Snapshot.Label}\": {preview.Replaced.Count} file(s) replaced, {preview.Added.Count} added, {preview.Removed.Count} removed, all verified.")
                + (before is null ? string.Empty : $" Your previous saves are in \"{before.Label}\"."), before);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SaveBackupException or DeploymentRefusedException)
        {
            _log.Error("saves", "Restoring a save snapshot was interrupted.", ex);
            var backup = before is null ? string.Empty : $" Your previous saves are in \"{before.Label}\".";
            return new SaveRestoreResult(false, "The restore was interrupted. " + ex.Message + backup, before);
        }
    }

    public SaveRestoreResult? ResumeInterrupted(KnownInstallation installation)
    {
        ArgumentNullException.ThrowIfNull(installation);
        _gate.Wait();
        try
        {
            using var operation = AcquireSaveLock();
            return Resume(installation);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Finishes an interrupted restore from its verified snapshot. Call with the gate held. Null if none.</summary>
    private SaveRestoreResult? Resume(KnownInstallation installation)
    {
        RestoreMarker? marker;
        try
        {
            marker = ReadPendingRestore(installation.Id);
        }
        catch (SaveBackupException ex)
        {
            return new SaveRestoreResult(false, ex.Message, null);
        }

        if (marker is null)
        {
            return null;
        }

        var before = marker.BeforeId is long id ? _store.Get(id) : null;
        var where = marker.BeforeLabel is null ? "No separate pre-restore snapshot was made." : $"Your previous saves are in \"{marker.BeforeLabel}\".";
        try
        {
            var (preview, files, removeTargets, _) = Preview(installation, marker.SnapshotId, CancellationToken.None);
            if (!preview.CanRestore)
            {
                return new SaveRestoreResult(false, $"A restore of \"{marker.SnapshotLabel}\" was interrupted and could not be finished yet: {string.Join(" ", preview.Problems)} {where}", before);
            }

            CheckPlan(installation, files, removeTargets, marker.Changes!, recovering: true);
            Write(installation, files, removeTargets, marker.Changes!);
            ClearMarker(installation.Id);
            _log.Info("saves", $"Finished the interrupted restore of save snapshot \"{marker.SnapshotLabel}\".");
            return new SaveRestoreResult(true, $"A restore of \"{marker.SnapshotLabel}\" was interrupted; it was finished and verified when ObsidianMM started. {where}", before);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SaveBackupException or DeploymentRefusedException)
        {
            _log.Error("saves", "Finishing an interrupted restore failed.", ex);
            return new SaveRestoreResult(false, $"A restore of \"{marker.SnapshotLabel}\" was interrupted and could not be finished: {ex.Message} {where}", before);
        }
    }

    private void CheckPlan(KnownInstallation installation, List<(SaveFileEntry Entry, string Source, string Target)> files,
        List<RemoveTarget> removeTargets, IReadOnlyList<RestoreChange> changes, bool recovering)
    {
        EnsureGameClosed(installation);
        var approved = changes.ToDictionary(change => change.Path, StringComparer.OrdinalIgnoreCase);
        foreach (var (entry, _, target) in files)
        {
            if (!approved.TryGetValue(target, out var change) || change.AfterHash != entry.Sha256 || change.TemporaryId is null)
            {
                throw new SaveBackupException("The snapshot or save location changed. Preview the restore again.");
            }

            SafeFiles.EnsurePlainFile(target);
            var current = SafeFiles.Sha256OrNull(target);
            if (current != change.BeforeHash && (!recovering || current != change.AfterHash))
            {
                throw new SaveBackupException($"{entry.RelativePath} changed after the restore was planned. Preview the restore again.");
            }
        }

        foreach (var target in removeTargets)
        {
            if (!approved.TryGetValue(target.Path, out var change) || change.AfterHash is not null
                || change.BeforeHash != SafeFiles.Sha256OrNull(target.Path))
            {
                throw new SaveBackupException($"{target.Display} changed after the restore was planned. Preview the restore again.");
            }
        }

        if (changes.Count(c => c.AfterHash is not null) != files.Count)
        {
            throw new SaveBackupException("The snapshot or save location changed. Preview the restore again.");
        }
    }

    private void EnsureGameClosed(KnownInstallation installation)
    {
        if (_probe.IsRunning(installation.RootPath))
        {
            throw new SaveBackupException("Close the game before restoring saves.");
        }
    }

    /// <remarks>Fault points (tests only): AfterTempWrite and AfterMove for each file written, AfterMove after each delete.</remarks>
    private void Write(KnownInstallation installation, List<(SaveFileEntry Entry, string Source, string Target)> files,
        List<RemoveTarget> removeTargets, IReadOnlyList<RestoreChange> changes)
    {
        var approved = changes.ToDictionary(change => change.Path, StringComparer.OrdinalIgnoreCase);
        foreach (var (entry, source, target) in files)
        {
            EnsureGameClosed(installation);
            var change = approved[target];
            var parent = Path.GetDirectoryName(target)!;
            var root = Path.GetPathRoot(parent)!;
            using var hold = SafeFiles.HoldFolders(root, parent, createMissing: true);
            SafeFiles.EnsurePlainFile(target);
            var current = SafeFiles.Sha256OrNull(target);
            if (current == change.AfterHash)
            {
                continue;
            }

            if (current != change.BeforeHash)
            {
                throw new SaveBackupException($"{entry.RelativePath} changed while the restore was running.");
            }

            var temporary = Path.Combine(parent, $".omm-{change.TemporaryId:N}.obsidianmm-restore");
            if (File.Exists(temporary))
            {
                SafeFiles.EnsurePlainFile(temporary);
                if (Hash(temporary) != entry.Sha256)
                {
                    throw new SaveBackupException("A restore temporary file changed and was left in place.");
                }
            }
            else
            {
                SafeFiles.CopyVerified(source, temporary, entry.Sha256);
            }

            _faults.Hit(FaultPoint.AfterTempWrite, -1);
            EnsureGameClosed(installation);
            SafeFiles.EnsurePlainFile(target);
            if (SafeFiles.Sha256OrNull(target) != change.BeforeHash)
            {
                throw new SaveBackupException($"{entry.RelativePath} changed while the restore was running.");
            }

            File.Move(temporary, target, overwrite: change.BeforeHash is not null);
            _faults.Hit(FaultPoint.AfterMove, -1);
        }

        foreach (var target in removeTargets)
        {
            EnsureGameClosed(installation);
            if (!File.Exists(target.Path))
            {
                continue;
            }

            var parent = Path.GetDirectoryName(target.Path)!;
            using var hold = SafeFiles.HoldFolders(Path.GetPathRoot(parent)!, parent);
            SafeFiles.EnsurePlainFile(target.Path);
            if (SafeFiles.Sha256OrNull(target.Path) != approved[target.Path].BeforeHash)
            {
                throw new SaveBackupException($"{target.Display} changed after the preview, so it was not deleted.");
            }

            File.Delete(target.Path);
            _faults.Hit(FaultPoint.AfterMove, -1);
        }

        foreach (var (entry, _, target) in files)
        {
            if (!File.Exists(target) || Hash(target) != entry.Sha256)
            {
                throw new SaveBackupException($"{entry.RelativePath} did not verify after the restore.");
            }
        }
    }

    // ───────────────────────────── Helpers ─────────────────────────────

    private FileStream AcquireSaveLock()
    {
        try
        {
            Directory.CreateDirectory(_paths.StateRoot);
            // Keep the lock file in place. Closing the handle releases the lock even after a crash.
            return new FileStream(Path.Combine(_paths.StateRoot, "save-operations.lock"),
                FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new SaveBackupException("Save operations could not be locked. Close any other ObsidianMM windows and try again. " + ex.Message);
        }
    }

    private string MarkerPath(long installationId) => Path.Combine(InstallationFolder(installationId), "restore-in-progress.json");

    private RestoreMarker? ReadPendingRestore(long installationId)
    {
        RestoreMarker? marker;
        try
        {
            var path = MarkerPath(installationId);
            SafeFiles.EnsurePlainFile(path);
            using var stream = File.OpenRead(path);
            marker = JsonSerializer.Deserialize<RestoreMarker>(stream);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or DeploymentRefusedException)
        {
            throw new SaveBackupException("The interrupted restore record could not be read. Check Diagnostics before changing save snapshots.");
        }

        var targets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var temporaryIds = new HashSet<Guid>();
        if (marker is null || marker.SnapshotId <= 0 || string.IsNullOrWhiteSpace(marker.SnapshotLabel)
            || marker.BeforeId is <= 0 || marker.BeforeId == marker.SnapshotId || marker.Changes is not { Length: > 0 }
            || marker.Changes.Any(change => change is null || string.IsNullOrWhiteSpace(change.Path)
                || !Path.IsPathFullyQualified(change.Path) || !targets.Add(change.Path)
                || (change.BeforeHash is null && change.AfterHash is null)
                || (change.BeforeHash is { } before && !IsSaveHash(before))
                || (change.AfterHash is { } after && (!IsSaveHash(after) || change.TemporaryId is not { } id
                    || id == Guid.Empty || !temporaryIds.Add(id)))
                || (change.AfterHash is null && change.TemporaryId is not null)))
        {
            throw new SaveBackupException("The interrupted restore record is damaged. Check Diagnostics before changing save snapshots.");
        }

        return marker;
    }

    private static bool IsSaveHash(string value) => value.Length == 64 && value.All(char.IsAsciiHexDigit);

    private void WriteMarker(long installationId, RestoreMarker marker, bool replace)
    {
        var path = MarkerPath(installationId);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporary = path + $".{Guid.NewGuid():N}.tmp";
        var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        try
        {
            using (stream)
            {
                stream.Write(JsonSerializer.SerializeToUtf8Bytes(marker));
                stream.Flush(flushToDisk: true);
            }

            File.Move(temporary, path, overwrite: replace);
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    private void ClearMarker(long installationId)
    {
        var path = MarkerPath(installationId);
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    private sealed record RestoreMarker(long SnapshotId, string SnapshotLabel, long? BeforeId, string? BeforeLabel, RestoreChange[]? Changes);

    private sealed record RestoreChange(string Path, string? BeforeHash, string? AfterHash, Guid? TemporaryId);

    private sealed record RemoveTarget(string Path, string Display);

    private string InstallationFolder(long installationId) =>
        Path.Combine(_paths.SaveSnapshotsDirectory, installationId.ToString(CultureInfo.InvariantCulture));

    private void Remove(SaveSnapshot snapshot)
    {
        var folder = Path.Combine(InstallationFolder(snapshot.InstallationId), snapshot.FolderName);
        if (Directory.Exists(folder) && (new DirectoryInfo(folder).Attributes & FileAttributes.ReparsePoint) == 0)
        {
            Directory.Delete(folder, recursive: true);
        }

        _store.Delete(snapshot.Id);
    }

    /// <summary>All files under a save location. Links anywhere inside are refused: saves are plain files.</summary>
    private static IEnumerable<(string Relative, FileInfo Info)> Enumerate(SaveRoot root)
    {
        var rootInfo = new DirectoryInfo(root.Path);
        if ((rootInfo.Attributes & FileAttributes.ReparsePoint) != 0)
        {
            throw new SaveBackupException($"{root.Description} is a link. ObsidianMM does not back up through links.");
        }

        var result = new List<(string, FileInfo)>();
        foreach (var entry in rootInfo.EnumerateFileSystemInfos("*", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = 0, IgnoreInaccessible = false }))
        {
            if ((entry.Attributes & FileAttributes.ReparsePoint) != 0)
            {
                throw new SaveBackupException($"The save folder contains a link ({entry.Name}). ObsidianMM does not back up through links.");
            }

            if (entry is FileInfo file && !IsRestoreTemporary(file.Name))
            {
                result.Add((Path.GetRelativePath(root.Path, file.FullName), file));
            }

            if (result.Count > MaxFiles)
            {
                throw new SaveBackupException($"The save folder has more than {MaxFiles} files.");
            }
        }

        return result.OrderBy(r => r.Item1, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static bool IsRestoreTemporary(string name) =>
        name.Length == 5 + 32 + 19 && name.StartsWith(".omm-", StringComparison.Ordinal)
        && name.EndsWith(".obsidianmm-restore", StringComparison.Ordinal)
        && Guid.TryParseExact(name.AsSpan(5, 32), "N", out _);

    private static string CopyWithHash(string source, string target)
    {
        using var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var output = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[81920];
        int read;
        while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
        {
            hash.AppendData(buffer, 0, read);
            output.Write(buffer, 0, read);
        }

        output.Flush(flushToDisk: true);
        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }

    private static string Hash(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        return Convert.ToHexStringLower(SHA256.HashData(stream));
    }

    private static string WriteManifest(DateTimeOffset created, List<SaveFileEntry> entries)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject();
            writer.WriteString("format", ManifestFormat);
            writer.WriteNumber("version", 1);
            writer.WriteString("createdUtc", created.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture));
            writer.WriteStartArray("files");
            foreach (var entry in entries)
            {
                writer.WriteStartObject();
                writer.WriteString("root", entry.RootKey);
                writer.WriteString("path", entry.RelativePath);
                writer.WriteNumber("size", entry.SizeBytes);
                writer.WriteString("sha256", entry.Sha256);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static List<SaveFileEntry> ReadManifest(string path)
    {
        if (!File.Exists(path) || new FileInfo(path).Length > 16 * 1024 * 1024)
        {
            throw new SaveBackupException("its file list is missing.");
        }

        using var document = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { MaxDepth = 6 });
        var root = document.RootElement;
        if (root.GetProperty("format").GetString() != ManifestFormat || root.GetProperty("version").GetInt32() != 1)
        {
            throw new SaveBackupException("its file list has an unknown format.");
        }

        return root.GetProperty("files").EnumerateArray().Select(f => new SaveFileEntry(
            f.GetProperty("root").GetString() ?? string.Empty,
            f.GetProperty("path").GetString() ?? string.Empty,
            f.GetProperty("size").GetInt64(),
            f.GetProperty("sha256").GetString() ?? string.Empty)).ToList();
    }

    private static string Display(SaveRoot root, string relative) => root.Key + ": " + relative.Replace(Path.DirectorySeparatorChar, '\\');

    private static string Clean(string label)
    {
        var clean = new string((label ?? string.Empty).Where(c => !char.IsControl(c)).ToArray()).Trim();
        return clean.Length == 0 ? "Save backup" : clean.Length > 80 ? clean[..80] : clean;
    }
}
