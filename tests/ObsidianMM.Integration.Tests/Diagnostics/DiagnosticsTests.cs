using System.IO.Compression;
using System.Text;
using ObsidianMM.Core.Diagnostics;
using ObsidianMM.Core.Games;
using ObsidianMM.Core.Installation;
using ObsidianMM.Core.Lifecycle;
using ObsidianMM.Core.Profiles;
using ObsidianMM.Deployment;
using ObsidianMM.Games;
using ObsidianMM.Games.Classification;
using ObsidianMM.Infrastructure.Archives;
using ObsidianMM.Infrastructure.Diagnostics;
using ObsidianMM.Infrastructure.Installation;
using ObsidianMM.Infrastructure.Storage;
using ObsidianMM.Integration.Tests.Deployment;

namespace ObsidianMM.Integration.Tests.Diagnostics;

/// <summary>Phase 17: Mod Doctor findings, pre-launch checks, the storage manager and the redacted log, on fixtures.</summary>
public sealed class DiagnosticsTests : DeploymentFixture
{
    private static readonly GameProfile VerifiedProfile = GameProfiles.BlackMythWukong with { IsVerified = true };

    private readonly SqliteModRepository _mods;
    private readonly SqliteLifecycleHistory _history;
    private readonly FileContentLibrary _library;
    private readonly ArchiveStager _stager;
    private readonly SqliteProfileStore _profiles;
    private readonly InstallService _installer;

    public DiagnosticsTests()
    {
        _mods = new SqliteModRepository(Database);
        _history = new SqliteLifecycleHistory(Database);
        _library = new FileContentLibrary(Paths);
        _stager = new ArchiveStager(Paths, new NoOpScanner("fixture"));
        _profiles = new SqliteProfileStore(Database);
        _installer = new InstallService(_library, _stager, new UnrealPackageClassifier(), Coordinator(), new ConflictScanner(Store), _mods,
            new SqliteInstallSettingsStore(Database), Paths, _history);
        _mods.CleanupOrphans();
    }

    private ModLifecycleService Lifecycle() => new(_library, _stager, Coordinator(), _mods, _history, Paths, null, _profiles, _profiles);

    private LifecycleGame Game() => new(Installation.Id, GameRoot, VerifiedProfile);

    private KnownInstallation Known => new(Installation.Id, VerifiedProfile.AdapterId, GameRoot, DetectionSource.Manual, "b1");

    private ModDoctor Doctor(long free = long.MaxValue) =>
        new(Lifecycle(), _mods, Store, Probe, Paths, _profiles, new SqliteUpdateStore(Database), null, null, _ => free);

    private async Task<long> Install(string name, string content)
    {
        var zip = Path.Combine(Root, "downloads", Guid.NewGuid().ToString("N")[..8], name + ".zip");
        Directory.CreateDirectory(Path.GetDirectoryName(zip)!);
        using (var archive = ZipFile.Open(zip, ZipArchiveMode.Create))
        {
            using var stream = archive.CreateEntry(name + "_P.pak").Open();
            stream.Write(Encoding.UTF8.GetBytes(content));
        }

        var session = await _installer.PrepareAsync(zip, new InstallTargetGame(Installation.Id, GameRoot, "b1", VerifiedProfile), CancellationToken.None);
        var preview = _installer.Preview(session, [], []);
        _installer.Install(preview, preview.Approval!);
        return preview.Registration!.ModVersionId;
    }

    private async Task<DoctorReport> Examine(ModDoctor? doctor = null) =>
        await (doctor ?? Doctor()).ExamineAsync(Game(), Known, null, CancellationToken.None);

    // ───────────────────────────── Mod Doctor and pre-launch ─────────────────────────────

    [Fact]
    public async Task A_healthy_setup_has_no_blockers_and_launch_is_allowed()
    {
        await Install("A", "a");
        var before = Snapshot();

        var report = await Examine();

        Assert.False(report.HasBlockers);
        Assert.True(PreLaunch.Evaluate(report, gameRunning: false).CanLaunch);
        Assert.Contains(report.Findings, f => f.Id == "unmanaged" && f.Evidence.Any(e => e.EndsWith("UserOwn_P.pak", StringComparison.Ordinal)));
        AssertSameFolder(before, Snapshot()); // Read-only.
    }

    [Theory]
    [InlineData(null, FindingSeverity.Info)]
    [InlineData(8, FindingSeverity.Warning)]
    [InlineData(7, null)]
    public async Task Save_findings_distinguish_a_missing_snapshot_from_a_stale_one(int? snapshotAgeDays, FindingSeverity? severity)
    {
        var now = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
        var saveFolder = Path.Combine(GameRoot, "b1", "Saved", "SaveGames");
        Directory.CreateDirectory(saveFolder);
        var snapshots = new SqliteSaveSnapshotStore(Database);
        if (snapshotAgeDays is int age)
        {
            snapshots.Add(Installation.Id, now.AddDays(-age), "Fixture", SnapshotKind.Manual, 1, 1, "fixture-snapshot");
        }

        var saves = new SaveBackupService(snapshots, Paths, Probe, GameProfiles.Find, Path.Combine(Root, "LocalAppData"));
        var doctor = new ModDoctor(Lifecycle(), _mods, Store, Probe, Paths, saves: saves, freeSpace: _ => long.MaxValue, time: new FixedTime(now));

        var report = await Examine(doctor);

        if (severity is null)
        {
            Assert.DoesNotContain(report.Findings, finding => finding.Id == ModDoctor.SaveBackupFindingId);
        }
        else
        {
            var finding = Assert.Single(report.Findings, finding => finding.Id == ModDoctor.SaveBackupFindingId);
            Assert.Equal(severity.Value, finding.Severity);
            Assert.Equal(FindingAction.OpenBackups, finding.Action);
        }

        Assert.True(PreLaunch.Evaluate(report, gameRunning: false).CanLaunch);
    }

    [Fact]
    public async Task Missing_or_changed_mod_files_block_launch_with_evidence()
    {
        await Install("A", "a");
        await Install("B", "b");
        File.Delete(Full($@"{DeployRoot}\A_P.pak"));
        File.WriteAllText(Full($@"{DeployRoot}\B_P.pak"), "changed by something else");

        var report = await Examine();

        var finding = Assert.Single(report.Findings, f => f.Id == "integrity");
        Assert.Equal(FindingSeverity.Blocker, finding.Severity);
        Assert.Equal(FindingAction.CheckFiles, finding.Action);
        Assert.Contains(finding.Evidence, e => e.Contains("A_P.pak is missing", StringComparison.Ordinal));
        Assert.Contains(finding.Evidence, e => e.Contains("B_P.pak is changed", StringComparison.Ordinal));
        Assert.False(PreLaunch.Evaluate(report, gameRunning: false).CanLaunch);
    }

    [Fact]
    public async Task Unmet_requirements_and_enabled_conflicts_block_launch()
    {
        var a = await Install("A", "a");
        var b = await Install("B", "b");
        var c = await Install("C", "c");
        ((IModRelationStore)_profiles).Add(Installation.Id, ModId(a), ModId(b), ModRelationKind.Requires);
        await Lifecycle().ApplyAsync(await Lifecycle().PlanAsync(Game(), LifecycleAction.Disable, [a], CancellationToken.None), CancellationToken.None);
        await Lifecycle().ApplyAsync(await Lifecycle().PlanAsync(Game(), LifecycleAction.Disable, [b], CancellationToken.None), CancellationToken.None);
        _mods.SetEnabled(Installation.Id, a, true); // As if something enabled A outside the normal checks.
        ((IModRelationStore)_profiles).Add(Installation.Id, ModId(a), ModId(c), ModRelationKind.Incompatible);

        var report = await Examine();

        Assert.Contains(report.Findings, f => f.Id == "requirements" && f.Severity == FindingSeverity.Blocker && f.Evidence.Single().Contains("A needs B", StringComparison.Ordinal));
        Assert.Contains(report.Findings, f => f.Id == "conflicts" && f.Severity == FindingSeverity.Blocker);
    }

    [Fact]
    public async Task Low_space_an_outdated_check_and_a_running_game_are_reported()
    {
        await Install("A", "a");
        Probe.Running = true;
        var outdated = new VerificationStatus(VerificationState.Outdated, VerifiedProfile, null, "The game build changed since the check.");

        var report = await Doctor(free: 1024).ExamineAsync(Game(), Known, outdated, CancellationToken.None);

        Assert.Contains(report.Findings, f => f.Id.StartsWith("space-", StringComparison.Ordinal) && f.Severity == FindingSeverity.Warning);
        Assert.Contains(report.Findings, f => f.Id == "verification" && f.Action == FindingAction.RunVerification);
        Assert.Contains(report.Findings, f => f.Id == "running");
        Assert.Equal("The game is already running.", PreLaunch.Evaluate(report, Probe.Running).Blockers[0]);
    }

    [Fact]
    public async Task Findings_have_no_score_and_blockers_come_first()
    {
        await Install("A", "a");
        File.Delete(Full($@"{DeployRoot}\A_P.pak"));

        var report = await Doctor(free: 1024).ExamineAsync(Game(), Known, null, CancellationToken.None);

        Assert.Equal(FindingSeverity.Blocker, report.Findings[0].Severity);
        Assert.Equal(report.Findings.OrderBy(f => f.Severity).Select(f => f.Id), report.Findings.Select(f => f.Id));
        Assert.DoesNotContain(typeof(DoctorReport).GetProperties(), p => p.Name.Contains("Score", StringComparison.OrdinalIgnoreCase));
    }

    private long ModId(long versionId) => _mods.ListInstalled(Installation.Id).Single(m => m.ModVersionId == versionId).ModId;

    // ───────────────────────────── Storage ─────────────────────────────

    [Fact]
    public async Task Only_archives_no_mod_uses_are_offered_and_removed_after_review()
    {
        var a = await Install("A", "a");
        await Install("B", "b");
        await Lifecycle().ApplyAsync(await Lifecycle().PlanAsync(Game(), LifecycleAction.Uninstall, [a], CancellationToken.None), CancellationToken.None);
        var manager = new StorageManager(Paths, new SqliteArchiveUsage(Database));

        var report = await manager.MeasureAsync(CancellationToken.None);

        var unused = Assert.Single(report.UnusedArchives, a => a.OriginalFileName == "A.zip");
        Assert.DoesNotContain(report.UnusedArchives, a => a.OriginalFileName == "B.zip");
        Assert.Contains(report.Categories, c => c.Name == "Mod archives" && c.Files == 2 && c.CanFreeSpace);
        var file = Path.Combine(Paths.LibraryRoot, unused.StoredRelativePath);
        Assert.True(File.Exists(file));

        var result = await manager.RemoveUnusedAsync([unused.Id], CancellationToken.None);

        Assert.Equal(1, result.Removed);
        Assert.False(File.Exists(file));
        Assert.DoesNotContain((await manager.MeasureAsync(CancellationToken.None)).UnusedArchives, a => a.OriginalFileName == "A.zip");
        Assert.Equal("b", File.ReadAllText(Full($@"{DeployRoot}\B_P.pak")));
    }

    [Fact]
    public async Task An_archive_that_is_in_use_is_never_removed_even_if_asked()
    {
        var a = await Install("A", "a");
        var usage = new SqliteArchiveUsage(Database);
        var archiveId = ArchiveOf(a);

        Assert.DoesNotContain(usage.ListUnused(), u => u.Id == archiveId);
        Assert.Null(usage.ForgetIfUnused(archiveId));

        var result = await new StorageManager(Paths, usage).RemoveUnusedAsync([archiveId], CancellationToken.None);

        Assert.Equal(0, result.Removed);
        Assert.Single(result.Skipped);
        Assert.Equal(archiveId, ArchiveOf(a));
    }

    [Fact]
    public async Task Disabled_mods_keep_their_archives()
    {
        var a = await Install("A", "a");
        await Lifecycle().ApplyAsync(await Lifecycle().PlanAsync(Game(), LifecycleAction.Disable, [a], CancellationToken.None), CancellationToken.None);

        Assert.DoesNotContain(new SqliteArchiveUsage(Database).ListUnused(), u => u.Id == ArchiveOf(a));
    }

    private long ArchiveOf(long modVersionId)
    {
        using var connection = Database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT archive_id FROM ModVersions WHERE id = $v;";
        command.Parameters.AddWithValue("$v", modVersionId);
        return (long)command.ExecuteScalar()!;
    }

    // ───────────────────────────── Log ─────────────────────────────

    [Fact]
    public void The_log_is_redacted_on_disk_and_reads_back_newest_last()
    {
        var folder = Path.Combine(Root, "logs");
        var log = new FileAppLog(folder, new RedactionContext("Hanuman", @"C:\Users\Hanuman", "MONKEY-PC"));

        log.Info("install", @"Installed C:\Users\Hanuman\Downloads\Cool.zip for hanuman");
        log.Error("nexus", "Download failed for nxm://blackmythwukong/mods/1/files/2?key=SECRET&expires=1", new IOException("broken pipe"));

        var text = string.Concat(Directory.GetFiles(folder).Select(File.ReadAllText));
        Assert.DoesNotContain("Hanuman", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("SECRET", text, StringComparison.Ordinal);
        var lines = log.ReadRecent(10);
        Assert.Equal(2, lines.Count);
        Assert.Contains("INFO  [install] Installed %USERPROFILE%\\Downloads\\Cool.zip for <user>", lines[0], StringComparison.Ordinal);
        Assert.Contains("ERROR [nexus]", lines[1], StringComparison.Ordinal);
        Assert.Contains("broken pipe", lines[1], StringComparison.Ordinal);
    }

    [Fact]
    public void Old_log_files_are_pruned_and_writing_never_throws()
    {
        var folder = Path.Combine(Root, "logs");
        Directory.CreateDirectory(folder);
        for (var day = 1; day <= 20; day++)
        {
            File.WriteAllText(Path.Combine(folder, $"obsidianmm-202601{day:00}.log"), "old" + Environment.NewLine);
        }

        var log = new FileAppLog(folder, new RedactionContext(null, null, null), new FixedTime(new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero)));
        log.Info("app", "started");

        Assert.Equal(FileAppLog.KeepFiles, Directory.GetFiles(folder, "obsidianmm-*.log").Length);
        Assert.True(File.Exists(Path.Combine(folder, "obsidianmm-20261201.log")));

        var broken = new FileAppLog(Path.Combine(Root, "logs", "obsidianmm-20261201.log", "not-a-folder"));
        broken.Info("app", "this cannot be written"); // Must not throw.
        Assert.Empty(broken.ReadRecent(5));
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
