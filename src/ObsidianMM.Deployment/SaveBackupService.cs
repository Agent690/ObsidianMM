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

    Task<SaveRestoreResult> RestoreAsync(KnownInstallation installation, long snapshotId, CancellationToken cancellationToken);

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
/// each file through a temporary file, and verifies the result; if anything fails, the saves are put back.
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

    public void SetPinned(long snapshotId, bool pinned) => _store.SetPinned(snapshotId, pinned);

    public void Delete(long snapshotId)
    {
        var snapshot = _store.Get(snapshotId) ?? throw new SaveBackupException("This snapshot no longer exists.");
        if (snapshot.Pinned)
        {
            throw new SaveBackupException("This snapshot is pinned. Unpin it first.");
        }

        Remove(snapshot);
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
        return await Task.Run(() => Preview(installation, snapshotId, cancellationToken).Preview, cancellationToken).ConfigureAwait(false);
    }

    private (SaveRestorePreview Preview, List<(SaveFileEntry Entry, string Source, string Target)> Files, List<RemoveTarget> RemoveTargets) Preview(
        KnownInstallation installation, long snapshotId, CancellationToken cancellationToken)
    {
        var snapshot = _store.Get(snapshotId) ?? throw new SaveBackupException("This snapshot no longer exists.");
        if (snapshot.InstallationId != installation.Id)
        {
            throw new SaveBackupException("This snapshot belongs to another game.");
        }

        var problems = new List<string>();
        var notes = new List<string>();
        var files = new List<(SaveFileEntry, string, string)>();
        var replaced = new List<string>();
        var added = new List<string>();
        var removed = new List<string>();
        var removeTargets = new List<RemoveTarget>();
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
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or SaveBackupException)
        {
            problems.Add("The snapshot is damaged or incomplete, so it cannot be restored: " + ex.Message);
            return (new SaveRestorePreview(snapshot, [], [], [], problems, notes), [], []);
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
            if (!File.Exists(target))
            {
                added.Add(Display(root, entry.RelativePath));
            }
            else if (Hash(target) != entry.Sha256)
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
                        removed.Add(Display(root, relative));
                        removeTargets.Add(new RemoveTarget(info.FullName, Hash(info.FullName), Display(root, relative)));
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

        if (problems.Count == 0)
        {
            notes.Add("Your current saves are backed up first, so this restore can be undone from the list.");
        }

        if (installation.Source == DetectionSource.Steam)
        {
            notes.Add("If Steam Cloud is on for this game, Steam may sync over the restored saves when the game next starts. Check the game's Steam Cloud setting first.");
        }

        return (new SaveRestorePreview(snapshot, replaced, added, removed, problems, notes), files, removeTargets);
    }

    public async Task<SaveRestoreResult> RestoreAsync(KnownInstallation installation, long snapshotId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(installation);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await Task.Run(() => Restore(installation, snapshotId, cancellationToken), cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    private SaveRestoreResult Restore(KnownInstallation installation, long snapshotId, CancellationToken cancellationToken)
    {
        var (preview, files, removeTargets) = Preview(installation, snapshotId, cancellationToken);
        if (!preview.CanRestore)
        {
            return new SaveRestoreResult(false, "Not restored: " + string.Join(" ", preview.Problems), null);
        }

        if (preview.ChangesNothing)
        {
            return new SaveRestoreResult(true, "Your saves already match this snapshot. Nothing was changed.", null);
        }

        // A verified copy of the current saves first. If that fails, nothing is touched.
        SaveSnapshot? before = null;
        if (Roots(installation).Any(r => r.Exists && Directory.EnumerateFileSystemEntries(r.Path).Any()))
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
        WriteMarker(installation.Id, new RestoreMarker(snapshotId, preview.Snapshot.Label, before?.Id, before?.Label));
        _faults.Hit(FaultPoint.AfterBegin, -1);

        // A file to be deleted that changed since the preview means the user's saves moved on: change nothing (BUG-005).
        var changed = removeTargets.Where(t => File.Exists(t.Path) && Hash(t.Path) != t.Sha256).Select(t => t.Display).ToList();
        if (changed.Count > 0)
        {
            ClearMarker(installation.Id);
            return new SaveRestoreResult(false, $"Not restored: {string.Join(", ", changed)} changed after the preview, so nothing was changed. Preview the restore again.", before);
        }

        try
        {
            Write(files, removeTargets);
            ClearMarker(installation.Id);
            _log.Info("saves", $"Restored save snapshot \"{preview.Snapshot.Label}\": {preview.Replaced.Count} replaced, {preview.Added.Count} added, {preview.Removed.Count} removed.");
            return new SaveRestoreResult(true, string.Create(CultureInfo.CurrentCulture,
                $"Restored \"{preview.Snapshot.Label}\": {preview.Replaced.Count} file(s) replaced, {preview.Added.Count} added, {preview.Removed.Count} removed, all verified.")
                + (before is null ? string.Empty : $" Your previous saves are in \"{before.Label}\"."), before);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SaveBackupException)
        {
            _log.Error("saves", "Restoring a save snapshot failed; putting the previous saves back.", ex);
            if (before is null)
            {
                ClearMarker(installation.Id);
                return new SaveRestoreResult(false, "The restore failed: " + ex.Message, null);
            }

            try
            {
                var (_, back, extra) = Preview(installation, before.Id, cancellationToken);
                Write(back, extra);
                ClearMarker(installation.Id);
                return new SaveRestoreResult(false, $"The restore failed ({ex.Message}). Your saves were put back as they were.", before);
            }
            catch (Exception rollback) when (rollback is IOException or UnauthorizedAccessException or SaveBackupException)
            {
                _log.Error("saves", "Putting the previous saves back failed.", rollback);
                ClearMarker(installation.Id);
                return new SaveRestoreResult(false, $"The restore failed and the previous saves could not be put back automatically. They are safe in \"{before.Label}\"; restore it from the list.", before);
            }
        }
    }

    public SaveRestoreResult? ResumeInterrupted(KnownInstallation installation)
    {
        ArgumentNullException.ThrowIfNull(installation);
        _gate.Wait();
        try
        {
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
        var markerPath = MarkerPath(installation.Id);
        if (!File.Exists(markerPath))
        {
            return null;
        }

        RestoreMarker? marker;
        try
        {
            marker = JsonSerializer.Deserialize<RestoreMarker>(File.ReadAllText(markerPath));
        }
        catch (JsonException)
        {
            marker = null;
        }

        if (marker is null)
        {
            return new SaveRestoreResult(false, "A save restore was interrupted, and its record is damaged, so it cannot be finished automatically. Check your saves; your previous saves are in the newest \"Before restoring\" snapshot.", null);
        }

        var before = marker.BeforeId is long id ? _store.Get(id) : null;
        var where = marker.BeforeLabel is null ? "There were no saves before it." : $"Your previous saves are in \"{marker.BeforeLabel}\".";
        try
        {
            var (preview, files, removeTargets) = Preview(installation, marker.SnapshotId, CancellationToken.None);
            if (!preview.CanRestore)
            {
                return new SaveRestoreResult(false, $"A restore of \"{marker.SnapshotLabel}\" was interrupted and could not be finished yet: {string.Join(" ", preview.Problems)} {where}", before);
            }

            Write(files, removeTargets);
            RemoveRestoreTemps(installation);
            ClearMarker(installation.Id);
            _log.Info("saves", $"Finished the interrupted restore of save snapshot \"{marker.SnapshotLabel}\".");
            return new SaveRestoreResult(true, $"A restore of \"{marker.SnapshotLabel}\" was interrupted; it was finished and verified when ObsidianMM started. {where}", before);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SaveBackupException)
        {
            _log.Error("saves", "Finishing an interrupted restore failed.", ex);
            return new SaveRestoreResult(false, $"A restore of \"{marker.SnapshotLabel}\" was interrupted and could not be finished: {ex.Message} {where}", before);
        }
    }

    /// <remarks>Fault points (tests only): AfterTempWrite and AfterMove for each file written, AfterMove after each delete.</remarks>
    private void Write(List<(SaveFileEntry Entry, string Source, string Target)> files, List<RemoveTarget> removeTargets)
    {
        foreach (var (entry, source, target) in files)
        {
            if (File.Exists(target) && Hash(target) == entry.Sha256)
            {
                continue;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            var temporary = target + ".obsidianmm-restore";
            if (File.Exists(temporary))
            {
                File.Delete(temporary); // Our own leftover from an interrupted restore.
            }

            // Copied, flushed to disk and hash-checked before the rename, so a power cut cannot leave a short save (BUG-003).
            try
            {
                SafeFiles.CopyVerified(source, temporary, entry.Sha256);
            }
            catch (IOException)
            {
                File.Delete(temporary); // Never leave a partial copy; the error says what went wrong.
                throw;
            }

            _faults.Hit(FaultPoint.AfterTempWrite, -1);
            File.Move(temporary, target, overwrite: true);
            _faults.Hit(FaultPoint.AfterMove, -1);
        }

        foreach (var target in removeTargets)
        {
            if (!File.Exists(target.Path))
            {
                continue;
            }

            // Re-checked right before deleting, like every other destructive step (BUG-005).
            if (Hash(target.Path) != target.Sha256)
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

    private string MarkerPath(long installationId) => Path.Combine(InstallationFolder(installationId), "restore-in-progress.json");

    private void WriteMarker(long installationId, RestoreMarker marker)
    {
        var path = MarkerPath(installationId);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporary = path + ".tmp";
        using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            stream.Write(JsonSerializer.SerializeToUtf8Bytes(marker));
            stream.Flush(flushToDisk: true);
        }

        File.Move(temporary, path, overwrite: true);
    }

    private void ClearMarker(long installationId)
    {
        var path = MarkerPath(installationId);
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    /// <summary>Deletes leftover <c>*.obsidianmm-restore</c> temp files (only ever ours) from the save folders, never through links.</summary>
    private void RemoveRestoreTemps(KnownInstallation installation)
    {
        foreach (var root in Roots(installation).Where(r => r.Exists))
        {
            var rootInfo = new DirectoryInfo(root.Path);
            if ((rootInfo.Attributes & FileAttributes.ReparsePoint) != 0)
            {
                continue;
            }

            var leftovers = rootInfo.EnumerateFileSystemInfos("*", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = 0, IgnoreInaccessible = false })
                .OfType<FileInfo>()
                .Where(f => (f.Attributes & FileAttributes.ReparsePoint) == 0 && f.Name.EndsWith(".obsidianmm-restore", StringComparison.OrdinalIgnoreCase))
                .ToList();
            foreach (var file in leftovers)
            {
                file.Delete();
            }
        }
    }

    private sealed record RestoreMarker(long SnapshotId, string SnapshotLabel, long? BeforeId, string? BeforeLabel);

    private sealed record RemoveTarget(string Path, string Sha256, string Display);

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

            if (entry is FileInfo file && !file.Name.EndsWith(".obsidianmm-restore", StringComparison.OrdinalIgnoreCase))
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
