using System.Text.Json;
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

    private SaveBackupService Service(int keep = 10, long free = long.MaxValue) =>
        new(_store, Paths, Probe, GameProfiles.Find, _localAppData, null, null, _ => free, keep);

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
        var result = await Service().RestoreAsync(_known, snapshot.Id, CancellationToken.None);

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

        var result = await service.RestoreAsync(_known, snapshot.Id, CancellationToken.None);

        Assert.True(result.Succeeded, result.Message);
        Assert.Equal(good.Item1, Folder(_gameSaves));
        Assert.Equal(good.Item2, Folder(_appDataSaves));
        Assert.Equal(SnapshotKind.BeforeRestore, result.Before!.Kind);

        // The pre-restore snapshot holds what was there, so the restore itself can be undone.
        Assert.True((await service.RestoreAsync(_known, result.Before.Id, CancellationToken.None)).Succeeded);
        Assert.Equal(broken.Item1, Folder(_gameSaves));
    }

    [Fact]
    public async Task A_damaged_snapshot_is_refused_and_the_saves_stay_as_they_are()
    {
        var snapshot = await Service().CreateAsync(_known, "Good", SnapshotKind.Manual, CancellationToken.None);
        File.WriteAllText(Path.Combine(SnapshotFolder(snapshot), "game", SteamId, "ArchiveSaveFile.1.sav"), "tampered");
        Write(_gameSaves, $@"{SteamId}\ArchiveSaveFile.1.sav", "current");
        var before = Folder(_gameSaves);

        var preview = await Service().PreviewRestoreAsync(_known, snapshot.Id, CancellationToken.None);
        var result = await Service().RestoreAsync(_known, snapshot.Id, CancellationToken.None);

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

        var result = await service.RestoreAsync(_known, oldest.Id, CancellationToken.None);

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
