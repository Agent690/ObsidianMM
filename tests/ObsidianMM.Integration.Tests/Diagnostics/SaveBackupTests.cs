using System.Text.Json;
using System.Text.Json.Nodes;
using ObsidianMM.Core.Diagnostics;
using ObsidianMM.Core.Games;
using ObsidianMM.Deployment;
using ObsidianMM.Games;
using ObsidianMM.Infrastructure.Diagnostics;
using ObsidianMM.Integration.Tests.Deployment;

namespace ObsidianMM.Integration.Tests.Diagnostics;

/// <summary>
/// Phase 17 save snapshots on a temporary fixture: two save locations (in the game folder and in a fake local AppData),
/// verified copies, atomic publish, retention with pins, and restore with preview, a pre-restore snapshot and verification.
/// </summary>
public sealed class SaveBackupTests : DeploymentFixture
{
    private const string SteamId = "76561198000000001";
    private readonly string _localAppData;
    private readonly string _gameSaves;
    private readonly string _appDataSaves;
    private readonly SqliteSaveSnapshotStore _store;
    private readonly KnownInstallation _known;

    public SaveBackupTests()
    {
        _localAppData = Path.Combine(Root, "LocalAppData");
        _gameSaves = Path.Combine(GameRoot, "b1", "Saved", "SaveGames");
        _appDataSaves = Path.Combine(_localAppData, "b1", "Saved", "SaveGames");
        Write(_gameSaves, $@"{SteamId}\ArchiveSaveFile.1.sav", "chapter one");
        Write(_gameSaves, $@"{SteamId}\ArchiveSaveFile.2.sav", "chapter two");
        Write(_appDataSaves, "settings.sav", "settings");
        _store = new SqliteSaveSnapshotStore(Database);
        _known = new KnownInstallation(Installation.Id, GameProfiles.BlackMythWukong.AdapterId, GameRoot, DetectionSource.Steam, "b1");
    }

    private SaveBackupService Service(int keep = 10, long free = long.MaxValue, IFaultInjector? faults = null) =>
        new(_store, Paths, Probe, GameProfiles.Find, _localAppData, null, null, _ => free, keep, faults);

    private async Task<SaveRestoreResult> RestoreFromCurrentPreviewAsync(SaveBackupService service, long snapshotId)
    {
        var preview = await service.PreviewRestoreAsync(_known, snapshotId, CancellationToken.None);
        return await service.RestoreAsync(_known, preview, CancellationToken.None);
    }

    private static void Write(string root, string relative, string content)
    {
        var path = Path.Combine(root, relative.Replace('\\', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }

    private static Dictionary<string, string> Folder(string root) =>
        Directory.Exists(root)
            ? Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories).ToDictionary(f => Path.GetRelativePath(root, f), File.ReadAllText)
            : [];

    private string SnapshotFolder(SaveSnapshot snapshot) => Path.Combine(Paths.SaveSnapshotsDirectory, Installation.Id.ToString(System.Globalization.CultureInfo.InvariantCulture), snapshot.FolderName);

    private string RestoreRecord(SaveSnapshot snapshot) => Path.Combine(Path.GetDirectoryName(SnapshotFolder(snapshot))!, "restore-in-progress.json");

    [Fact]
    public async Task A_snapshot_copies_every_save_location_with_a_verified_manifest()
    {
        var snapshot = await Service().CreateAsync(_known, "First", SnapshotKind.Manual, CancellationToken.None);

        Assert.Equal(3, snapshot.FileCount);
        Assert.Equal("chapter one", File.ReadAllText(Path.Combine(SnapshotFolder(snapshot), "game", SteamId, "ArchiveSaveFile.1.sav")));
        Assert.Equal("settings", File.ReadAllText(Path.Combine(SnapshotFolder(snapshot), "appdata", "settings.sav")));
        using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(SnapshotFolder(snapshot), SaveBackupService.ManifestName)));
        Assert.Equal(3, manifest.RootElement.GetProperty("files").GetArrayLength());
        Assert.All(manifest.RootElement.GetProperty("files").EnumerateArray(), f => Assert.Equal(64, f.GetProperty("sha256").GetString()!.Length));
        Assert.Empty(Directory.EnumerateDirectories(Path.GetDirectoryName(SnapshotFolder(snapshot))!, ".tmp-*")); // Published atomically, nothing left over.
        Assert.Equal("chapter one", File.ReadAllText(Path.Combine(_gameSaves, SteamId, "ArchiveSaveFile.1.sav"))); // The saves were only read.
    }

    [Fact]
    public async Task Nothing_is_backed_up_or_restored_while_the_game_runs()
    {
        var snapshot = await Service().CreateAsync(_known, "First", SnapshotKind.Manual, CancellationToken.None);
        Write(_gameSaves, $@"{SteamId}\ArchiveSaveFile.1.sav", "changed");
        Probe.Running = true;

        await Assert.ThrowsAsync<SaveBackupException>(() => Service().CreateAsync(_known, "Second", SnapshotKind.Manual, CancellationToken.None));
        var result = await RestoreFromCurrentPreviewAsync(Service(), snapshot.Id);

        Assert.False(result.Succeeded);
        Assert.Equal("changed", File.ReadAllText(Path.Combine(_gameSaves, SteamId, "ArchiveSaveFile.1.sav")));
        Assert.Single(_store.List(Installation.Id));
    }

    [Fact]
    public async Task Without_enough_free_space_no_snapshot_is_made()
    {
        await Assert.ThrowsAsync<SaveBackupException>(() => Service(free: 1).CreateAsync(_known, "First", SnapshotKind.Manual, CancellationToken.None));

        Assert.Empty(_store.List(Installation.Id));
    }

    [Fact]
    public async Task Restore_previews_exact_changes_backs_up_first_and_puts_the_snapshot_back()
    {
        var service = Service();
        var snapshot = await service.CreateAsync(_known, "Good", SnapshotKind.Manual, CancellationToken.None);
        var good = (Folder(_gameSaves), Folder(_appDataSaves));
        Write(_gameSaves, $@"{SteamId}\ArchiveSaveFile.1.sav", "corrupted");
        File.Delete(Path.Combine(_gameSaves, SteamId, "ArchiveSaveFile.2.sav"));
        Write(_gameSaves, $@"{SteamId}\ArchiveSaveFile.3.sav", "new after the snapshot");
        var broken = (Folder(_gameSaves), Folder(_appDataSaves));

        var preview = await service.PreviewRestoreAsync(_known, snapshot.Id, CancellationToken.None);

        Assert.True(preview.CanRestore, string.Join(" ", preview.Problems));
        Assert.Equal(new[] { $@"game: {SteamId}\ArchiveSaveFile.1.sav" }, preview.Replaced);
        Assert.Equal(new[] { $@"game: {SteamId}\ArchiveSaveFile.2.sav" }, preview.Added);
        Assert.Equal(new[] { $@"game: {SteamId}\ArchiveSaveFile.3.sav" }, preview.Removed);

        var result = await service.RestoreAsync(_known, preview, CancellationToken.None);

        Assert.True(result.Succeeded, result.Message);
        Assert.Equal(good.Item1, Folder(_gameSaves));
        Assert.Equal(good.Item2, Folder(_appDataSaves));
        Assert.Equal(SnapshotKind.BeforeRestore, result.Before!.Kind);

        // The pre-restore snapshot holds what was there, so the restore itself can be undone.
        Assert.True((await RestoreFromCurrentPreviewAsync(service, result.Before.Id)).Succeeded);
        Assert.Equal(broken.Item1, Folder(_gameSaves));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_changed_save_folder_requires_a_fresh_restore_preview(bool newFile)
    {
        var service = Service();
        var snapshot = await service.CreateAsync(_known, "Good", SnapshotKind.Manual, CancellationToken.None);
        Write(_gameSaves, $@"{SteamId}\ArchiveSaveFile.1.sav", "Current");
        var approved = await service.PreviewRestoreAsync(_known, snapshot.Id, CancellationToken.None);
        Assert.True(approved.CanRestore);
        Assert.False(approved.ChangesNothing);

        var changedFile = newFile ? "ArchiveSaveFile.3.sav" : "ArchiveSaveFile.1.sav";
        Write(_gameSaves, $@"{SteamId}\{changedFile}", "New progress");
        var current = Folder(_gameSaves);

        var result = await service.RestoreAsync(_known, approved, CancellationToken.None);

        Assert.False(result.Succeeded);
        Assert.Contains("Preview", result.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(current, Folder(_gameSaves));
        Assert.Single(_store.List(Installation.Id));
    }

    // ───────────────────────────── S02: interrupted restores (BUG-001, BUG-003, BUG-005) ─────────────────────────────

    /// <summary>"Good" snapshot, then the saves change: file 1 replaced, file 2 deleted, file 3 new. Returns the good state.</summary>
    private async Task<(SaveSnapshot Good, Dictionary<string, string> Game, Dictionary<string, string> AppData)> Diverged()
    {
        var good = await Service().CreateAsync(_known, "Good", SnapshotKind.Manual, CancellationToken.None);
        var state = (Folder(_gameSaves), Folder(_appDataSaves));
        Write(_gameSaves, $@"{SteamId}\ArchiveSaveFile.1.sav", "corrupted");
        File.Delete(Path.Combine(_gameSaves, SteamId, "ArchiveSaveFile.2.sav"));
        Write(_gameSaves, $@"{SteamId}\ArchiveSaveFile.3.sav", "new after the snapshot");
        return (good, state.Item1, state.Item2);
    }

    private int LeftoverTemps() =>
        new[] { _gameSaves, _appDataSaves }.Where(Directory.Exists)
            .Sum(r => Directory.EnumerateFiles(r, "*.obsidianmm-restore", SearchOption.AllDirectories).Count());

    public static TheoryData<FaultPoint, int> RestoreCrashes() => new()
    {
        { FaultPoint.AfterBegin, 1 },       // backed up, nothing written yet
        { FaultPoint.AfterTempWrite, 1 },   // first file copied, not yet renamed
        { FaultPoint.AfterMove, 1 },        // first file in place
        { FaultPoint.AfterTempWrite, 2 },
        { FaultPoint.AfterMove, 2 },        // both files in place, extra file not yet deleted
        { FaultPoint.AfterMove, 3 },        // extra file deleted, final check not done
    };

    [Theory]
    [MemberData(nameof(RestoreCrashes))]
    public async Task A_restore_interrupted_at_any_point_is_finished_at_the_next_start(FaultPoint point, int hit)
    {
        var (good, game, appData) = await Diverged();
        await Assert.ThrowsAsync<SimulatedCrashException>(() =>
            RestoreFromCurrentPreviewAsync(Service(faults: new CrashOnHit(point, hit)), good.Id));

        var resumed = Service().ResumeInterrupted(_known); // the next start

        Assert.NotNull(resumed);
        Assert.True(resumed.Succeeded, resumed.Message);
        Assert.Contains("Before restoring", resumed.Message, StringComparison.Ordinal); // says where the previous saves are
        Assert.Equal(game, Folder(_gameSaves));
        Assert.Equal(appData, Folder(_appDataSaves));
        Assert.Equal(0, LeftoverTemps());
        Assert.Null(Service().ResumeInterrupted(_known)); // done once, not again
    }

    [Fact]
    public async Task An_unexpected_save_change_after_the_rename_requires_review()
    {
        var (good, _, _) = await Diverged();
        await Assert.ThrowsAsync<SimulatedCrashException>(() =>
            RestoreFromCurrentPreviewAsync(Service(faults: new CrashOnHit(FaultPoint.AfterMove, 2)), good.Id));
        foreach (var file in Directory.EnumerateFiles(_gameSaves, "*.sav", SearchOption.AllDirectories))
        {
            File.WriteAllText(file, string.Empty); // what an unflushed write can look like after power loss
        }

        var resumed = Service().ResumeInterrupted(_known);

        Assert.NotNull(resumed);
        Assert.False(resumed.Succeeded);
        Assert.Contains("changed", resumed.Message, StringComparison.Ordinal);
        Assert.All(Folder(_gameSaves).Values, value => Assert.Empty(value));
    }

    [Fact]
    public async Task Recovery_preserves_new_saves_and_does_not_continue_the_restore()
    {
        var (good, _, _) = await Diverged();
        await Assert.ThrowsAsync<SimulatedCrashException>(() =>
            RestoreFromCurrentPreviewAsync(Service(faults: new CrashOnHit(FaultPoint.AfterMove, 1)), good.Id));
        Write(_gameSaves, $@"{SteamId}\NewAfterCrash.sav", "new progress");
        var before = Folder(_gameSaves);

        var resumed = Service().ResumeInterrupted(_known);

        Assert.NotNull(resumed);
        Assert.False(resumed.Succeeded);
        Assert.Contains("NewAfterCrash.sav", resumed.Message, StringComparison.Ordinal);
        Assert.Equal(before, Folder(_gameSaves));
    }

    [Fact]
    public async Task No_backup_captures_an_unfinished_restore_and_the_previous_saves_can_still_be_put_back()
    {
        var (good, _, _) = await Diverged();
        await Assert.ThrowsAsync<SimulatedCrashException>(() =>
            RestoreFromCurrentPreviewAsync(Service(faults: new CrashOnHit(FaultPoint.AfterMove, 1)), good.Id));
        var broken = (Folder(_gameSaves), Folder(_appDataSaves)); // half restored
        File.Delete(Path.Combine(SnapshotFolder(good), "appdata", "settings.sav")); // and the snapshot is damaged meanwhile
        var snapshots = _store.List(Installation.Id).Count;

        var resumed = Service().ResumeInterrupted(_known);

        Assert.False(resumed?.Succeeded);
        Assert.Contains("Before restoring", resumed!.Message, StringComparison.Ordinal);
        await Assert.ThrowsAsync<SaveBackupException>(() => Service().CreateAsync(_known, "Half restored", SnapshotKind.Manual, CancellationToken.None));
        Assert.Equal(snapshots, _store.List(Installation.Id).Count); // nothing captured the half-restored saves
        Assert.Equal(broken.Item1, Folder(_gameSaves));
        Assert.Equal(broken.Item2, Folder(_appDataSaves));

        // The way out: restore the pre-restore snapshot.
        var before = _store.List(Installation.Id).Single(x => x.Kind == SnapshotKind.BeforeRestore);
        Assert.True((await RestoreFromCurrentPreviewAsync(Service(), before.Id)).Succeeded);
        Assert.Null(Service().ResumeInterrupted(_known));
    }

    [Fact]
    public async Task An_unfinished_restore_preserves_its_record_and_snapshots()
    {
        var (source, _, _) = await Diverged();
        var other = await Service().CreateAsync(_known, "Other", SnapshotKind.Manual, CancellationToken.None);
        Write(_appDataSaves, "settings.sav", "more recent settings");
        await Assert.ThrowsAsync<SimulatedCrashException>(() =>
            RestoreFromCurrentPreviewAsync(Service(faults: new CrashOnHit(FaultPoint.AfterBegin, 1)), source.Id));
        var marker = RestoreRecord(source);
        var record = File.ReadAllText(marker);
        var previous = _store.List(Installation.Id).Single(x => x.Kind == SnapshotKind.BeforeRestore);

        var service = Service();
        var preview = await service.PreviewRestoreAsync(_known, other.Id, CancellationToken.None);
        Assert.False(preview.CanRestore);
        Assert.False((await service.RestoreAsync(_known, preview, CancellationToken.None)).Succeeded);
        Assert.Throws<SaveBackupException>(() => service.Delete(source.Id));
        Assert.Throws<SaveBackupException>(() => service.Delete(previous.Id));
        Assert.Equal(record, File.ReadAllText(marker));
        Assert.True(Directory.Exists(SnapshotFolder(source)));
        Assert.True(Directory.Exists(SnapshotFolder(previous)));
    }

    [Fact]
    public async Task An_incomplete_recovery_record_is_reported_and_keeps_the_snapshots()
    {
        var (source, _, _) = await Diverged();
        await Assert.ThrowsAsync<SimulatedCrashException>(() =>
            RestoreFromCurrentPreviewAsync(Service(faults: new CrashOnHit(FaultPoint.AfterBegin, 1)), source.Id));
        var path = RestoreRecord(source);
        var record = JsonNode.Parse(File.ReadAllText(path))!;
        record["Changes"] = new JsonArray();
        File.WriteAllText(path, record.ToJsonString());
        var saves = Folder(_gameSaves);

        var service = Service();
        var result = service.ResumeInterrupted(_known);

        Assert.NotNull(result);
        Assert.False(result.Succeeded);
        Assert.Contains("damaged", result.Message, StringComparison.Ordinal);
        Assert.Throws<SaveBackupException>(() => service.Delete(source.Id));
        Assert.True(File.Exists(path));
        Assert.Equal(saves, Folder(_gameSaves));
    }

    [Fact]
    public async Task A_confirmed_return_to_previous_saves_can_close_recovery_without_a_new_snapshot()
    {
        var (source, _, _) = await Diverged();
        await Assert.ThrowsAsync<SimulatedCrashException>(() =>
            RestoreFromCurrentPreviewAsync(Service(faults: new CrashOnHit(FaultPoint.AfterBegin, 1)), source.Id));
        var snapshots = _store.List(Installation.Id);
        var previous = snapshots.Single(x => x.Kind == SnapshotKind.BeforeRestore);
        var service = Service();
        var preview = await service.PreviewRestoreAsync(_known, previous.Id, CancellationToken.None);

        Assert.True(preview.ChangesNothing);
        Assert.True(preview.ResolvesPendingRestore);
        Assert.True((await service.RestoreAsync(_known, preview, CancellationToken.None)).Succeeded);
        Assert.False(File.Exists(RestoreRecord(source)));
        Assert.Equal(snapshots.Count, _store.List(Installation.Id).Count);
    }

    [Fact]
    public async Task A_pre_restore_snapshot_missing_an_affected_location_cannot_close_recovery()
    {
        var (source, _, _) = await Diverged();
        File.Delete(Path.Combine(_appDataSaves, "settings.sav"));
        await Assert.ThrowsAsync<SimulatedCrashException>(() =>
            RestoreFromCurrentPreviewAsync(Service(faults: new CrashOnHit(FaultPoint.AfterMove, 3)), source.Id));
        var previous = _store.List(Installation.Id).Single(x => x.Kind == SnapshotKind.BeforeRestore);

        var preview = await Service().PreviewRestoreAsync(_known, previous.Id, CancellationToken.None);

        Assert.False(preview.CanRestore);
        Assert.Contains(preview.Problems, problem => problem.Contains("every save location", StringComparison.Ordinal));
        Assert.True(File.Exists(RestoreRecord(source)));
    }

    [Fact]
    public async Task A_second_service_cannot_delete_a_snapshot_during_restore()
    {
        var (source, _, _) = await Diverged();
        var other = await Service().CreateAsync(_known, "Other", SnapshotKind.Manual, CancellationToken.None);
        var second = Service();
        var first = Service(faults: new DoOnHit(FaultPoint.AfterBegin, () =>
            Assert.Throws<SaveBackupException>(() => second.Delete(other.Id))));

        Assert.True((await RestoreFromCurrentPreviewAsync(first, source.Id)).Succeeded);
        Assert.True(Directory.Exists(SnapshotFolder(other)));
        second.Delete(other.Id);
        Assert.False(Directory.Exists(SnapshotFolder(other)));
    }

    [Fact]
    public async Task A_file_changed_after_the_preview_is_not_deleted_and_nothing_is_changed()
    {
        var (good, _, _) = await Diverged();
        var extra = Path.Combine(_gameSaves, SteamId, "ArchiveSaveFile.3.sav");
        var service = Service(faults: new DoOnHit(FaultPoint.AfterBegin, () => File.WriteAllText(extra, "played on after the preview")));
        var expected = Folder(_gameSaves);
        expected[Path.Combine(SteamId, "ArchiveSaveFile.3.sav")] = "played on after the preview";

        var result = await RestoreFromCurrentPreviewAsync(service, good.Id);

        Assert.False(result.Succeeded);
        Assert.Contains("ArchiveSaveFile.3.sav", result.Message, StringComparison.Ordinal);
        Assert.Equal(expected, Folder(_gameSaves)); // the newer file is kept and nothing else was written
        Assert.Null(Service().ResumeInterrupted(_known));
    }

    [Fact]
    public async Task The_restore_preview_mentions_Steam_Cloud_for_a_Steam_game()
    {
        var (good, _, _) = await Diverged();

        var preview = await Service().PreviewRestoreAsync(_known, good.Id, CancellationToken.None);

        Assert.Contains(preview.Notes, n => n.Contains("Steam Cloud", StringComparison.Ordinal));
    }

    /// <summary>Simulates a crash on the n-th time the fault point is reached.</summary>
    private sealed class CrashOnHit(FaultPoint point, int hit) : IFaultInjector
    {
        private int _count;

        public void Hit(FaultPoint p, int seq)
        {
            if (p == point && ++_count == hit)
            {
                throw new SimulatedCrashException(p, _count);
            }
        }
    }

    /// <summary>Runs an action the first time the fault point is reached, like another program acting at that moment.</summary>
    private sealed class DoOnHit(FaultPoint point, Action action) : IFaultInjector
    {
        private bool _done;

        public void Hit(FaultPoint p, int seq)
        {
            if (p == point && !_done)
            {
                _done = true;
                action();
            }
        }
    }

    [Fact]
    public async Task A_damaged_snapshot_is_refused_and_the_saves_stay_as_they_are()
    {
        var snapshot = await Service().CreateAsync(_known, "Good", SnapshotKind.Manual, CancellationToken.None);
        File.WriteAllText(Path.Combine(SnapshotFolder(snapshot), "game", SteamId, "ArchiveSaveFile.1.sav"), "tampered");
        Write(_gameSaves, $@"{SteamId}\ArchiveSaveFile.1.sav", "current");
        var before = Folder(_gameSaves);

        var preview = await Service().PreviewRestoreAsync(_known, snapshot.Id, CancellationToken.None);
        var result = await Service().RestoreAsync(_known, preview, CancellationToken.None);

        Assert.False(preview.CanRestore);
        Assert.False(result.Succeeded);
        Assert.Equal(before, Folder(_gameSaves));
        Assert.Single(_store.List(Installation.Id)); // No pre-restore snapshot either: nothing was attempted.
    }

    [Fact]
    public async Task A_manifest_path_outside_the_save_folder_is_refused()
    {
        var snapshot = await Service().CreateAsync(_known, "Good", SnapshotKind.Manual, CancellationToken.None);
        var manifestPath = Path.Combine(SnapshotFolder(snapshot), SaveBackupService.ManifestName);
        File.WriteAllText(manifestPath, File.ReadAllText(manifestPath).Replace($@"{SteamId}\\ArchiveSaveFile.1.sav", @"..\\..\\..\\evil.sav", StringComparison.Ordinal));

        var preview = await Service().PreviewRestoreAsync(_known, snapshot.Id, CancellationToken.None);

        Assert.False(preview.CanRestore);
        Assert.Contains(preview.Problems, p => p.Contains("outside the save folder", StringComparison.Ordinal));
        Assert.False(File.Exists(Path.Combine(GameRoot, "b1", "evil.sav")));
    }

    [Fact]
    public async Task Old_unpinned_snapshots_are_removed_only_after_a_new_one_and_pins_are_kept()
    {
        var service = Service(keep: 3);
        var pinned = await service.CreateAsync(_known, "Keep me", SnapshotKind.Manual, CancellationToken.None);
        service.SetPinned(pinned.Id, true);
        for (var i = 0; i < 5; i++)
        {
            await service.CreateAsync(_known, $"Backup {i}", SnapshotKind.Manual, CancellationToken.None);
        }

        var left = _store.List(Installation.Id);

        Assert.Equal(4, left.Count);
        Assert.Contains(left, s => s.Id == pinned.Id);
        Assert.Equal(new[] { "Backup 4", "Backup 3", "Backup 2" }, left.Where(s => !s.Pinned).Select(s => s.Label));
        Assert.Equal(4, Directory.EnumerateDirectories(Path.Combine(Paths.SaveSnapshotsDirectory, Installation.Id.ToString(System.Globalization.CultureInfo.InvariantCulture))).Count());
        Assert.Throws<SaveBackupException>(() => service.Delete(pinned.Id));
    }

    [Fact]
    public async Task The_snapshot_being_restored_is_never_removed_by_the_pre_restore_snapshot()
    {
        var service = Service(keep: 2);
        var oldest = await service.CreateAsync(_known, "Oldest", SnapshotKind.Manual, CancellationToken.None);
        await service.CreateAsync(_known, "Newer", SnapshotKind.Manual, CancellationToken.None);
        Write(_gameSaves, $@"{SteamId}\ArchiveSaveFile.1.sav", "changed");

        var result = await RestoreFromCurrentPreviewAsync(service, oldest.Id);

        Assert.True(result.Succeeded, result.Message);
        Assert.Equal("chapter one", File.ReadAllText(Path.Combine(_gameSaves, SteamId, "ArchiveSaveFile.1.sav")));
    }

    [Fact]
    public async Task A_game_without_saves_explains_where_it_looked()
    {
        Directory.Delete(_gameSaves, recursive: true);
        Directory.Delete(_appDataSaves, recursive: true);

        var ex = await Assert.ThrowsAsync<SaveBackupException>(() => Service().CreateAsync(_known, "First", SnapshotKind.Manual, CancellationToken.None));

        Assert.Contains("No save files were found", ex.Message, StringComparison.Ordinal);
        Assert.All(Service().Roots(_known), r => Assert.False(r.Exists));
    }

    [Fact]
    public void The_before_launch_setting_is_off_by_default_and_persists()
    {
        Assert.False(Service().BackupBeforeLaunch);

        Service().BackupBeforeLaunch = true;

        Assert.True(new SqliteSaveSnapshotStore(Database).BackupBeforeLaunch);
    }
}
