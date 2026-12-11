using System.Globalization;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using ObsidianMM.Core.Games;
using ObsidianMM.Core.Installation;
using ObsidianMM.Core.Lifecycle;
using ObsidianMM.Core.Updates;
using ObsidianMM.Deployment;
using ObsidianMM.Games;
using ObsidianMM.Games.Classification;
using ObsidianMM.Infrastructure.Archives;
using ObsidianMM.Infrastructure.Installation;
using ObsidianMM.Infrastructure.Storage;
using ObsidianMM.Integration.Tests.Deployment;
using ObsidianMM.Providers.Nexus;

namespace ObsidianMM.Integration.Tests.Installation;

/// <summary>
/// Phase 14: an update is registered as a new, disabled version (the game folder does not change), then a previewed
/// version switch deploys it; switching back (or undo) is the rollback. Pins block updates and switches.
/// </summary>
public sealed class UpdateTests : DeploymentFixture
{
    private const string Domain = "blackmythwukong";
    private static readonly GameProfile VerifiedProfile = GameProfiles.BlackMythWukong with { AdapterId = "fixture-game", IsVerified = true };

    private readonly SqliteModRepository _mods;
    private readonly SqliteLifecycleHistory _history;
    private readonly FileContentLibrary _library;
    private readonly ArchiveStager _stager;
    private readonly SqliteUpdateStore _updates;
    private readonly InstallService _installer;

    public UpdateTests()
    {
        _mods = new SqliteModRepository(Database);
        _history = new SqliteLifecycleHistory(Database);
        _library = new FileContentLibrary(Paths);
        _stager = new ArchiveStager(Paths, new NoOpScanner("fixture"));
        _updates = new SqliteUpdateStore(Database);
        _installer = new InstallService(_library, _stager, new UnrealPackageClassifier(), Coordinator(), new ConflictScanner(Store), _mods,
            new SqliteInstallSettingsStore(Database), Paths, _history, _updates);
        _mods.CleanupOrphans();
    }

    private ModLifecycleService Lifecycle(IFaultInjector? faults = null) => new(_library, _stager, Coordinator(faults), _mods, _history, Paths, _updates);

    private LifecycleGame Game() => new(Installation.Id, GameRoot, VerifiedProfile);

    private string Read(string name) => File.ReadAllText(Full($@"{DeployRoot}\{name}"));

    private bool Exists(string name) => File.Exists(Full($@"{DeployRoot}\{name}"));

    private InstalledMod Mod(long id) => _mods.ListInstalled(Installation.Id).Single(m => m.ModVersionId == id);

    /// <summary>Builds a zip and records it as a completed Nexus download of the given file, like the download queue does.</summary>
    private string Download(string name, long fileId, string version, params (string Path, string Content)[] entries) =>
        Download(9, name, fileId, version, entries);

    private string Download(long nexusModId, string name, long fileId, string version, params (string Path, string Content)[] entries)
    {
        var zip = Path.Combine(Root, "downloads", name);
        Directory.CreateDirectory(Path.GetDirectoryName(zip)!);
        using (var archive = ZipFile.Open(zip, ZipArchiveMode.Create))
        {
            foreach (var (entryPath, content) in entries)
            {
                using var stream = archive.CreateEntry(entryPath).Open();
                stream.Write(Encoding.UTF8.GetBytes(content));
            }
        }

        var sha = Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(zip)));
        using var connection = Database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO DownloadJobs (provider, url_redacted, state, created_utc, updated_utc, file_name, archive_sha256, target_key, version_label)
            VALUES ('nexus', 'https://example.invalid/[redacted]', 'completed', '2026-01-01T00:00:00Z', '2026-01-01T00:00:00Z', $n, $s, $k, $v);
            """;
        command.Parameters.AddWithValue("$n", name);
        command.Parameters.AddWithValue("$s", sha);
        command.Parameters.AddWithValue("$k", new ProviderFileRef(ProviderFileRef.Nexus, Domain, nexusModId, fileId).Key);
        command.Parameters.AddWithValue("$v", version);
        command.ExecuteNonQuery();
        return zip;
    }

    private async Task<InstallPreview> Preview(string zip)
    {
        var session = await _installer.PrepareAsync(zip, new InstallTargetGame(Installation.Id, GameRoot, "b1", VerifiedProfile), CancellationToken.None);
        return _installer.Preview(session, [], []);
    }

    private async Task<long> Install(string zip)
    {
        var preview = await Preview(zip);
        _installer.Install(preview, preview.Approval!);
        return preview.Registration!.ModVersionId;
    }

    private async Task<(long Old, long New)> InstallThenRegisterUpdate()
    {
        var v1 = await Install(Download("Cool-1.0.zip", 100, "1.0", ("Cool_P.pak", "one")));
        var preview = await Preview(Download("Cool-2.0.zip", 200, "2.0", ("Cool_P.pak", "two"), ("Cool_Extra_P.pak", "extra")));
        Assert.True(preview.RegistersOnly);
        Assert.False(preview.Decision.AutoApproved);
        _installer.Install(preview, preview.Approval!);
        return (v1, preview.Registration!.ModVersionId);
    }

    [Fact]
    public async Task A_downloaded_mod_is_linked_to_its_Nexus_file_and_version()
    {
        var id = await Install(Download("Cool-1.0.zip", 100, "1.0", ("Cool_P.pak", "one")));

        var linked = Assert.Single(_updates.ListLinked(Installation.Id));
        Assert.Equal(id, linked.ModVersionId);
        Assert.Equal(100, linked.Source.FileId);
        Assert.Equal("1.0", Mod(id).VersionLabel);
    }

    [Fact]
    public async Task An_update_is_registered_as_a_disabled_version_without_touching_the_game_folder()
    {
        var v1 = await Install(Download("Cool-1.0.zip", 100, "1.0", ("Cool_P.pak", "one")));
        var before = Snapshot();

        var preview = await Preview(Download("Cool-2.0.zip", 200, "2.0", ("Cool_P.pak", "two")));

        Assert.True(preview.RegistersOnly);
        Assert.Equal(v1, preview.UpdateOf!.ModVersionId);
        Assert.True(preview.Decision.Allowed);
        Assert.True(preview.Decision.RequiresConfirmation);
        Assert.Empty(preview.Decision.Blockers); // The installed version's own file is not a conflict.
        var result = _installer.Install(preview, preview.Approval!);

        Assert.Equal(0, result.FilesWritten);
        AssertSameFolder(before, Snapshot());
        var v2 = Mod(preview.Registration!.ModVersionId);
        Assert.Equal(Mod(v1).ModId, v2.ModId);
        Assert.False(v2.Enabled);
        Assert.Equal("2.0", v2.VersionLabel);
        Assert.True(Mod(v1).Enabled);
        Assert.Equal("one", Read("Cool_P.pak"));
    }

    [Fact]
    public async Task A_pinned_mod_refuses_updates()
    {
        var v1 = await Install(Download("Cool-1.0.zip", 100, "1.0", ("Cool_P.pak", "one")));
        _updates.SetPinned(v1, true);

        var preview = await Preview(Download("Cool-2.0.zip", 200, "2.0", ("Cool_P.pak", "two")));

        Assert.False(preview.Decision.Allowed);
        Assert.Contains(preview.Decision.Blockers, b => b.Contains("pinned", StringComparison.Ordinal));
        Assert.Null(preview.Registration);
        Assert.Single(_mods.ListInstalled(Installation.Id));
    }

    [Fact]
    public async Task Switching_versions_swaps_the_files_and_switching_back_rolls_back()
    {
        var (v1, v2) = await InstallThenRegisterUpdate();

        var plan = await Lifecycle().PlanSwitchAsync(Game(), v1, v2, CancellationToken.None);
        Assert.True(plan.IsSwitch);
        Assert.True(plan.CanApply, string.Join(" ", plan.Blockers));
        Assert.True((await Lifecycle().ApplyAsync(plan, CancellationToken.None)).AllSucceeded);

        Assert.Equal("two", Read("Cool_P.pak"));
        Assert.Equal("extra", Read("Cool_Extra_P.pak"));
        Assert.False(Mod(v1).Enabled);
        Assert.True(Mod(v2).Enabled);

        var back = await Lifecycle().PlanSwitchAsync(Game(), v2, v1, CancellationToken.None);
        Assert.True((await Lifecycle().ApplyAsync(back, CancellationToken.None)).AllSucceeded);

        Assert.Equal("one", Read("Cool_P.pak"));
        Assert.False(Exists("Cool_Extra_P.pak"));
        Assert.True(Mod(v1).Enabled);
        Assert.False(Mod(v2).Enabled);
    }

    [Theory]
    [InlineData(FaultPoint.BeforeDatabaseCommit)]
    [InlineData(FaultPoint.AfterDatabaseCommit)]
    public async Task Interrupted_switch_rollback_keeps_restored_files_and_enabled_state_in_sync(FaultPoint interruption)
    {
        var (previous, update) = await InstallThenRegisterUpdate();
        using var cancellation = new CancellationTokenSource();
        var lifecycle = Lifecycle(new InterruptSwitchRollback(cancellation, interruption));
        var plan = await lifecycle.PlanSwitchAsync(Game(), previous, update, CancellationToken.None);
        Assert.True(plan.CanApply, string.Join(" ", plan.Blockers));

        await Assert.ThrowsAsync<SimulatedCrashException>(() => lifecycle.ApplyAsync(plan, cancellation.Token));
        var recovery = Coordinator().Recover();
        Assert.False(recovery.NeedsAttention, string.Join(" ", recovery.Problems));

        if (interruption == FaultPoint.AfterDatabaseCommit)
        {
            Assert.Equal(1, recovery.RolledForward);
            Assert.Equal("one", Read("Cool_P.pak"));
            Assert.True(Mod(previous).Enabled);
        }
        else
        {
            Assert.Equal(1, recovery.RolledBack);
            Assert.False(Exists("Cool_P.pak"));
            Assert.False(Mod(previous).Enabled);
        }

        Assert.False(Mod(update).Enabled);
        Assert.False(Exists("Cool_Extra_P.pak"));
    }

    private sealed class InterruptSwitchRollback(CancellationTokenSource cancellation, FaultPoint interruption) : IFaultInjector
    {
        public void Hit(FaultPoint point, int seq)
        {
            if (point == FaultPoint.AfterDatabaseCommit && !cancellation.IsCancellationRequested)
            {
                cancellation.Cancel(); // The old version is disabled. Cancelling the switch now starts its rollback.
                return;
            }

            if (cancellation.IsCancellationRequested && point == interruption)
            {
                throw new SimulatedCrashException(point, seq);
            }
        }
    }

    [Fact]
    public async Task Undo_of_a_version_switch_restores_the_previous_version()
    {
        var (v1, v2) = await InstallThenRegisterUpdate();
        var plan = await Lifecycle().PlanSwitchAsync(Game(), v1, v2, CancellationToken.None);
        await Lifecycle().ApplyAsync(plan, CancellationToken.None);

        var undo = await Lifecycle().PlanUndoAsync(Game(), CancellationToken.None);
        Assert.True(undo.IsSwitch);
        Assert.True(undo.CanApply, string.Join(" ", undo.Blockers));
        Assert.True((await Lifecycle().ApplyAsync(undo, CancellationToken.None)).AllSucceeded);

        Assert.Equal("one", Read("Cool_P.pak"));
        Assert.False(Exists("Cool_Extra_P.pak"));
        Assert.True(Mod(v1).Enabled);
    }

    [Fact]
    public async Task A_pinned_version_is_not_switched_away_from()
    {
        var (v1, v2) = await InstallThenRegisterUpdate();
        _updates.SetPinned(v1, true);

        var plan = await Lifecycle().PlanSwitchAsync(Game(), v1, v2, CancellationToken.None);

        Assert.False(plan.CanApply);
        Assert.Contains(plan.Blockers, b => b.Contains("pinned", StringComparison.Ordinal));
        Assert.True(Mod(v1).Pinned);
    }

    [Fact]
    public async Task Switching_to_a_version_of_another_mod_is_refused()
    {
        var a = await Install(Download("Cool-1.0.zip", 100, "1.0", ("Cool_P.pak", "one")));
        var b = await Install(Download(10, "Other.zip", 300, "1.0", ("Other_P.pak", "other")));
        await Lifecycle().ApplyAsync(await Lifecycle().PlanAsync(Game(), LifecycleAction.Disable, [b], CancellationToken.None), CancellationToken.None);

        var plan = await Lifecycle().PlanSwitchAsync(Game(), a, b, CancellationToken.None);

        Assert.False(plan.CanApply);
    }

    [Fact]
    public async Task Uninstall_and_undo_keep_the_Nexus_link()
    {
        var id = await Install(Download("Cool-1.0.zip", 100, "1.0", ("Cool_P.pak", "one")));
        var plan = await Lifecycle().PlanAsync(Game(), LifecycleAction.Uninstall, [id], CancellationToken.None);
        await Lifecycle().ApplyAsync(plan, CancellationToken.None);
        Assert.Empty(_updates.ListLinked(Installation.Id));

        var undo = await Lifecycle().PlanUndoAsync(Game(), CancellationToken.None);
        Assert.True((await Lifecycle().ApplyAsync(undo, CancellationToken.None)).AllSucceeded);

        var linked = Assert.Single(_updates.ListLinked(Installation.Id));
        Assert.Equal(100, linked.Source.FileId);
        Assert.Equal("1.0", linked.VersionLabel);
        Assert.Equal("one", Read("Cool_P.pak"));
    }

    [Fact]
    public async Task Compatibility_is_invalidated_when_the_game_build_changes()
    {
        var id = await Install(Download("Cool-1.0.zip", 100, "1.0", ("Cool_P.pak", "one")));
        _updates.Record(id, Installation.Id, "v1|build-1", CompatibilityState.Tested, "owner");

        Assert.Equal(0, _updates.InvalidateOtherBuilds(Installation.Id, "v1|build-1"));
        Assert.False(Assert.Single(_updates.ListLatest(Installation.Id)).Invalidated);

        Assert.Equal(1, _updates.InvalidateOtherBuilds(Installation.Id, "v1|build-2"));
        var record = Assert.Single(_updates.ListLatest(Installation.Id));
        Assert.True(record.Invalidated);
        Assert.Equal(CompatibilityState.Tested, record.State);

        _updates.Record(id, Installation.Id, "v1|build-2", CompatibilityState.Tested, "owner");
        Assert.False(Assert.Single(_updates.ListLatest(Installation.Id)).Invalidated);
    }

    [Fact]
    public void Update_settings_are_off_by_default_and_persist()
    {
        Assert.False(_updates.AutomaticChecks);
        Assert.Null(_updates.LastCheckedUtc);

        _updates.AutomaticChecks = true;
        var when = new DateTimeOffset(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);
        _updates.LastCheckedUtc = when;

        var reopened = new SqliteUpdateStore(Database);
        Assert.True(reopened.AutomaticChecks);
        Assert.Equal(when, reopened.LastCheckedUtc);
    }

    // ───────────────────────────── Update rules and the Nexus check ─────────────────────────────

    private static LinkedVersion Linked(long fileId, bool pinned = false, long versionId = 1) =>
        new(1, versionId, "Cool", true, pinned, "1.0", new ProviderFileRef(ProviderFileRef.Nexus, Domain, 9, fileId));

    private static NexusFileInfo NexusFile(long id, string version, string category = "MAIN") => new(id, "Cool", $"Cool-{version}.zip", version, category, 10);

    [Fact]
    public void Evaluate_follows_the_replacement_chain_to_the_newest_file()
    {
        var list = new NexusFileList([NexusFile(100, "1.0", "OLD_VERSION"), NexusFile(200, "2.0", "OLD_VERSION"), NexusFile(300, "3.0")],
            [new NexusFileUpdate(100, 200), new NexusFileUpdate(200, 300)]);

        var result = NexusUpdateChecker.Evaluate(Linked(100), list);

        Assert.Equal(UpdateStatus.UpdateAvailable, result.Status);
        Assert.Equal(300, result.NewFileId);
        Assert.Equal("3.0", result.NewVersion);
    }

    [Fact]
    public void Evaluate_reports_up_to_date_outdated_and_ignores_loops()
    {
        Assert.Equal(UpdateStatus.UpToDate, NexusUpdateChecker.Evaluate(Linked(100), new NexusFileList([NexusFile(100, "1.0")], [])).Status);
        Assert.Equal(UpdateStatus.Outdated, NexusUpdateChecker.Evaluate(Linked(100), new NexusFileList([NexusFile(100, "1.0", "ARCHIVED")], [])).Status);
        Assert.Equal(UpdateStatus.Outdated, NexusUpdateChecker.Evaluate(Linked(100), new NexusFileList([], [])).Status);

        // A replacement that is itself archived is not offered.
        var archived = new NexusFileList([NexusFile(100, "1.0"), NexusFile(200, "2.0", "ARCHIVED")], [new NexusFileUpdate(100, 200)]);
        Assert.Equal(UpdateStatus.UpToDate, NexusUpdateChecker.Evaluate(Linked(100), archived).Status);

        var loop = new NexusFileList([NexusFile(100, "1.0"), NexusFile(200, "2.0")], [new NexusFileUpdate(100, 200), new NexusFileUpdate(200, 100)]);
        Assert.Equal(200, NexusUpdateChecker.Evaluate(Linked(100), loop).NewFileId);
    }

    [Theory]
    [InlineData(false, null, false)]
    [InlineData(true, null, true)]
    [InlineData(true, -1, false)]
    [InlineData(true, -25, true)]
    [InlineData(true, 5, true)]
    public void Automatic_checks_run_at_most_once_a_day_and_only_when_on(bool enabled, int? lastHoursAgo, bool expected)
    {
        var now = new DateTimeOffset(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);
        DateTimeOffset? last = lastHoursAgo is { } h ? now.AddHours(h) : null;
        Assert.Equal(expected, UpdateRules.ShouldCheckAutomatically(enabled, last, now));
    }

    [Fact]
    public async Task The_check_skips_pinned_mods_and_stops_at_the_rate_limit()
    {
        var a = await Install(Download("A.zip", 100, "1.0", ("A_P.pak", "a")));
        var b = await Install(Download(11, "B.zip", 400, "1.0", ("B_P.pak", "b")));
        var c = await Install(Download(12, "C.zip", 500, "1.0", ("C_P.pak", "c")));
        _updates.SetPinned(a, true);
        using var handler = new CountingHttp(HttpStatusCode.TooManyRequests);
        using var http = new HttpClient(handler);
        var secrets = new MemorySecrets();
        secrets.Set(NexusService.ApiKeySecret, "key");
        var checker = new NexusUpdateChecker(new NexusApiClient(http, "1.0"), secrets, _updates, _updates);

        var results = await checker.CheckAsync(Installation.Id, CancellationToken.None);

        Assert.Equal(UpdateStatus.Pinned, results.Single(r => r.Installed.ModVersionId == a).Status);
        Assert.All(results.Where(r => r.Installed.ModVersionId != a), r => Assert.Equal(UpdateStatus.CheckFailed, r.Status));
        Assert.Equal(1, handler.Count); // After the first 429, nothing else is requested.
        Assert.NotNull(_updates.LastCheckedUtc);
        Assert.Contains(results, r => r.Installed.ModVersionId == b);
        Assert.Contains(results, r => r.Installed.ModVersionId == c);
    }

    [Fact]
    public async Task The_check_needs_a_connected_account()
    {
        using var handler = new CountingHttp(HttpStatusCode.OK);
        using var http = new HttpClient(handler);
        var checker = new NexusUpdateChecker(new NexusApiClient(http, "1.0"), new MemorySecrets(), _updates, _updates);

        await Assert.ThrowsAsync<NexusAuthException>(() => checker.CheckAsync(Installation.Id, CancellationToken.None));
    }

    private sealed class CountingHttp(HttpStatusCode status) : HttpMessageHandler
    {
        public int Count { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Count++;
            var response = new HttpResponseMessage(status) { Content = new StringContent("{}") };
            response.Headers.Add("x-rl-hourly-remaining", "0");
            response.Headers.Add("x-rl-daily-remaining", "0");
            response.Headers.Add("x-rl-hourly-reset", DateTimeOffset.UtcNow.AddHours(1).ToString("O", CultureInfo.InvariantCulture));
            return Task.FromResult(response);
        }
    }

    private sealed class MemorySecrets : Core.Storage.ISecretStore
    {
        private readonly Dictionary<string, string> _values = [];

        public void Set(string name, string secret) => _values[name] = secret;

        public bool TryGet(string name, out string secret)
        {
            if (_values.TryGetValue(name, out var value))
            {
                secret = value;
                return true;
            }

            secret = string.Empty;
            return false;
        }

        public bool Remove(string name) => _values.Remove(name);
    }
}
