using System.IO;
using Microsoft.Data.Sqlite;
using ObsidianMM.Application.Mods;
using ObsidianMM.Core.Deployment;
using ObsidianMM.Core.Diagnostics;
using ObsidianMM.Core.Games;
using ObsidianMM.Core.Installation;
using ObsidianMM.Core.Storage;
using ObsidianMM.Core.Updates;
using ObsidianMM.Deployment;
using ObsidianMM.Desktop.Navigation;
using ObsidianMM.Desktop.Updates;
using ObsidianMM.Desktop.ViewModels;
using ObsidianMM.Games;
using ObsidianMM.Games.Classification;
using ObsidianMM.Infrastructure.Database;

namespace ObsidianMM.Desktop.Tests;

public sealed class DiagnosticsPagesTests : IDisposable
{
    private static readonly KnownInstallation Game = new(3, GameProfiles.BlackMythWukong.AdapterId, @"C:\Games\Fixture", DetectionSource.Steam, "b1");
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "ObsidianMM.DiagPages." + Guid.NewGuid().ToString("N"));

    public DiagnosticsPagesTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    // ───────────────────────────── Backups ─────────────────────────────

    [Fact]
    public async Task Backing_up_shows_the_result_and_lists_the_snapshot()
    {
        var saves = new FakeSaves();
        var vm = new BackupsViewModel(new TestActiveGame(Game), saves) { Label = "Before boss" };

        await vm.BackUpCommand.ExecuteAsync(null);

        Assert.Equal("Before boss", saves.LastLabel);
        Assert.Contains("verified", vm.StatusText, StringComparison.Ordinal);
        Assert.Single(vm.Snapshots);
        Assert.Contains("folder detected", vm.LocationsText, StringComparison.Ordinal);
        Assert.Contains("may not contain your active saves", vm.LocationsText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_timeline_flags_the_latest_snapshot_only_while_it_is_stale()
    {
        var saves = new FakeSaves { CreatedUtc = DateTimeOffset.UtcNow.AddDays(-8) };
        var vm = new BackupsViewModel(new TestActiveGame(Game), saves);
        Assert.False(vm.HasStaleLatestSnapshot);

        await vm.BackUpCommand.ExecuteAsync(null);
        Assert.True(vm.HasStaleLatestSnapshot);

        saves.CreatedUtc = DateTimeOffset.UtcNow;
        await vm.BackUpCommand.ExecuteAsync(null);
        Assert.False(vm.HasStaleLatestSnapshot);
    }

    [Fact]
    public async Task The_snapshot_timeline_heading_counts_the_snapshots()
    {
        // Original Glass kit (08_Backups.png): "Restore Points (42)", with the real count only.
        var saves = new FakeSaves();
        var vm = new BackupsViewModel(new TestActiveGame(Game), saves);
        Assert.Equal("Snapshot timeline", vm.SnapshotsTitle);

        await vm.BackUpCommand.ExecuteAsync(null);

        Assert.Equal("Snapshot timeline · 1", vm.SnapshotsTitle);
    }

    [Fact]
    public async Task A_restore_is_previewed_and_only_runs_after_confirmation()
    {
        var saves = new FakeSaves();
        var vm = new BackupsViewModel(new TestActiveGame(Game), saves);
        await vm.BackUpCommand.ExecuteAsync(null);

        await vm.Snapshots[0].RestoreCommand.ExecuteAsync(null);

        Assert.True(vm.HasPreview);
        Assert.Contains("Replace: game: 1\\a.sav", vm.PreviewLines);
        Assert.Equal(0, saves.Restores);

        await vm.ConfirmRestoreCommand.ExecuteAsync(null);

        Assert.Equal(1, saves.Restores);
        Assert.False(vm.HasPreview);
        Assert.Equal("Restored.", vm.StatusText);
    }

    [Fact]
    public async Task A_blocked_restore_cannot_be_confirmed()
    {
        var saves = new FakeSaves { Problem = "Close the game first." };
        var vm = new BackupsViewModel(new TestActiveGame(Game), saves);
        await vm.BackUpCommand.ExecuteAsync(null);

        await vm.Snapshots[0].RestoreCommand.ExecuteAsync(null);

        Assert.Contains("Blocked: Close the game first.", vm.PreviewLines);
        Assert.False(vm.ConfirmRestoreCommand.CanExecute(null));
    }

    [Fact]
    public async Task Pinned_snapshots_cannot_be_deleted_from_the_list()
    {
        var saves = new FakeSaves();
        var vm = new BackupsViewModel(new TestActiveGame(Game), saves);
        await vm.BackUpCommand.ExecuteAsync(null);

        vm.Snapshots[0].PinCommand.Execute(null);

        Assert.Contains("Pinned", vm.Snapshots[0].Details, StringComparison.Ordinal);
        Assert.False(vm.Snapshots[0].DeleteCommand.CanExecute(null));
    }

    [Fact]
    public async Task Deleting_a_snapshot_requires_its_own_confirmation()
    {
        var vm = new BackupsViewModel(new TestActiveGame(Game), new FakeSaves()) { Label = "Before boss" };
        await vm.BackUpCommand.ExecuteAsync(null);

        vm.Snapshots[0].DeleteCommand.Execute(null);
        Assert.Single(vm.Snapshots);
        Assert.Contains("Before boss", vm.DeletePrompt, StringComparison.Ordinal);
        Assert.Contains("current saves will be kept", vm.DeletePrompt, StringComparison.Ordinal);
        vm.CancelDeleteCommand.Execute(null);
        Assert.False(vm.ConfirmDeleteCommand.CanExecute(null));
        Assert.Single(vm.Snapshots);

        vm.Snapshots[0].DeleteCommand.Execute(null);
        vm.ConfirmDeleteCommand.Execute(null);

        Assert.Empty(vm.Snapshots);
        Assert.False(vm.HasPendingDelete);
    }

    // ───────────────────────────── Diagnostics ─────────────────────────────

    private sealed record Setup(DiagnosticsViewModel Vm, FakeDoctor Doctor, FakeShell Shell, FakeSaves Saves, FakeStorage Storage, MyModsViewModel MyMods,
        TestActiveGame Active, FakeProbe Probe);

    private Setup Create(string? savePath = null, Func<long, RecoveryReport>? recover = null, IGameVerification? verification = null, IModUpdates? updates = null)
    {
        var root = Path.Combine(_dir, "Game");
        foreach (var directory in GameProfiles.BlackMythWukong.RequiredDirectories)
        {
            Directory.CreateDirectory(Path.Combine(root, directory.Replace('\\', Path.DirectorySeparatorChar)));
        }

        foreach (var relative in GameProfiles.BlackMythWukong.RequiredFiles)
        {
            var path = Path.Combine(root, relative.Replace('\\', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, "Inert test fixture");
        }

        var active = new TestActiveGame(Game with { RootPath = root });
        var lifecycle = new LifecycleFlowTests.FakeLifecycle([new InstalledMod(1, 1, "Alpha", new string('a', 64), "Alpha.zip", true, 1)]);
        var myMods = new MyModsViewModel(new FakeStager(), new FakeFilePicker(), new ArchiveClassificationQuery(new UnrealPackageClassifier(), GameProfiles.All), active, null, null, null, lifecycle,
            verification: verification, updates: updates);
        var doctor = new FakeDoctor();
        var shell = new FakeShell();
        var saves = new FakeSaves();
        var storage = new FakeStorage();
        var probe = new FakeProbe();
        var vm = new DiagnosticsViewModel(active, myMods, doctor, probe, shell, storage, new MemoryLog(), new FakeSavePicker(savePath),
            GameProfiles.Find, saves, "No interrupted changes found at startup.", recover);
        return new Setup(vm, doctor, shell, saves, storage, myMods, active, probe);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Retry_recovery_reports_database_failures_and_releases_the_command(bool damaged)
    {
        var s = Create(recover: _ => throw (damaged
            ? new DatabaseDamagedException("Database integrity check failed.", null)
            : new SqliteException("Database is busy.", 5)));

        Assert.True(s.Vm.RetryRecoveryCommand.CanExecute(null));
        await s.Vm.RetryRecoveryCommand.ExecuteAsync(null);

        Assert.Contains("Recovery could not be retried", s.Vm.StartupText, StringComparison.Ordinal);
        Assert.Contains("backups were kept", s.Vm.StartupText, StringComparison.Ordinal);
        Assert.True(s.Vm.RetryRecoveryCommand.CanExecute(null));
    }

    // A03a: Diagnostics and the pre-launch check read the game build themselves. They never judge compatibility against the
    // build My Mods happened to read last, and every known build they read is observed, so notes from other builds stop counting.
    [Fact]
    public async Task A03a_checks_and_pre_launch_use_the_current_build_through_A_B_A_without_a_My_Mods_refresh()
    {
        var verification = new CompatibilityViewTests.SwitchableVerification { Fingerprint = "fp-A" };
        var updates = new CompatibilityViewTests.RecordingUpdates();
        var s = Create(verification: verification, updates: updates);

        verification.Fingerprint = "fp-B"; // The game was updated while My Mods still shows build A.
        await s.Vm.RunChecksAsync();

        Assert.Equal("fp-B", s.Doctor.LastVerification?.CurrentFingerprint);
        Assert.Equal((3L, "fp-B"), updates.Observed[^1]);

        verification.Fingerprint = "fp-A"; // And rolled back before launching.
        await s.Vm.LaunchCommand.ExecuteAsync(null);

        Assert.Equal(2, s.Doctor.Checks);
        Assert.Equal("fp-A", s.Doctor.LastVerification?.CurrentFingerprint);
        Assert.Equal((3L, "fp-A"), updates.Observed[^1]);
        Assert.Contains((3L, "fp-B"), updates.Observed);
    }

    [Fact]
    public async Task A03a_final_prelaunch_fingerprint_change_is_observed_even_when_launch_is_refused()
    {
        var verification = new CompatibilityViewTests.SwitchableVerification { Fingerprint = "fp-A" };
        var updates = new CompatibilityViewTests.RecordingUpdates();
        var s = Create(verification: verification, updates: updates);
        var installation = s.Active.ActiveInstallation!;
        var profile = GameProfiles.BlackMythWukong;
        var path = Path.Combine(installation.RootPath, profile.RequiredFiles[0].Replace('\\', Path.DirectorySeparatorChar));
        var before = GameVerificationService.Fingerprint(profile, installation.RootPath, installation.BuildId);
        s.Doctor.BeforeExamine = () =>
        {
            File.AppendAllText(path, "changed inert fixture");
            return Task.CompletedTask;
        };
        await s.Vm.LaunchCommand.ExecuteAsync(null);
        var after = GameVerificationService.Fingerprint(profile, installation.RootPath, installation.BuildId);
        Assert.NotNull(after);
        Assert.NotEqual(before, after);
        Assert.Equal(0, s.Shell.Launches);
        Assert.Contains("build changed", s.Vm.LaunchStatus, StringComparison.OrdinalIgnoreCase);
        Assert.Contains((installation.Id, after), updates.Observed);
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("   ", false)]
    [InlineData("fp-A", true)]
    public async Task A03a_checks_never_reuse_an_earlier_build_when_the_current_one_is_unknown_or_unreadable(string? fingerprint, bool fail)
    {
        var verification = new CompatibilityViewTests.SwitchableVerification { Fingerprint = "fp-A" };
        var updates = new CompatibilityViewTests.RecordingUpdates();
        var s = Create(verification: verification, updates: updates);
        var observedBefore = updates.Observed.Count;

        verification.Fingerprint = fingerprint;
        verification.Fail = fail;
        await s.Vm.RunChecksAsync();

        Assert.Equal(1, s.Doctor.Checks);
        Assert.False(CompatibilityEvidence.IsKnownBuild(s.Doctor.LastVerification?.CurrentFingerprint));
        Assert.Equal(observedBefore, updates.Observed.Count);
    }

    private static DoctorFinding Finding(FindingSeverity severity, string title, FindingAction action = FindingAction.None) =>
        new(title, severity, title, "Because.", ["evidence"], action, null);

    [Fact]
    public async Task Checks_list_findings_with_a_summary_and_no_score()
    {
        var s = Create();
        s.Doctor.Findings = [Finding(FindingSeverity.Warning, "Low space"), Finding(FindingSeverity.Info, "A note")];

        await s.Vm.RunChecksCommand.ExecuteAsync(null);

        Assert.Equal(2, s.Vm.Findings.Count);
        Assert.Contains("nothing blocks launching, 1 warning(s), 1 note(s)", s.Vm.Summary, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_mod_doctor_heading_counts_the_findings()
    {
        // Original Glass kit (13_Diagnostics.png) shows "Issues Found: 2"; only the real count is shown.
        var s = Create();
        Assert.Equal("Mod Doctor", s.Vm.DoctorTitle);

        s.Doctor.Findings = [Finding(FindingSeverity.Warning, "Low space"), Finding(FindingSeverity.Info, "A note")];
        await s.Vm.RunChecksCommand.ExecuteAsync(null);
        Assert.Equal("Mod Doctor · 2 findings", s.Vm.DoctorTitle);

        s.Doctor.Findings = [Finding(FindingSeverity.Info, "A note")];
        await s.Vm.RunChecksCommand.ExecuteAsync(null);
        Assert.Equal("Mod Doctor · 1 finding", s.Vm.DoctorTitle);

        s.Doctor.Findings = [];
        await s.Vm.RunChecksCommand.ExecuteAsync(null);
        Assert.Equal("Mod Doctor", s.Vm.DoctorTitle);
    }

    [Fact]
    public async Task Findings_are_grouped_by_severity_without_losing_rows_or_actions()
    {
        var s = Create();
        s.Doctor.Findings =
        [
            Finding(FindingSeverity.Info, "Info"),
            Finding(FindingSeverity.Warning, "First warning"),
            Finding(FindingSeverity.Blocker, "Missing file", FindingAction.CheckFiles),
            Finding(FindingSeverity.Warning, "Second warning"),
        ];

        await s.Vm.RunChecksCommand.ExecuteAsync(null);

        var groups = s.Vm.FindingGroups;
        Assert.Equal(new[] { "Blocks launch", "Warning", "Note" }, groups.Select(group => group.Label));
        Assert.True(Assert.Single(groups[0].Rows).CanAct);
        Assert.Equal(new[] { "First warning", "Second warning" }, groups[1].Rows.Select(row => row.Title));

        s.Doctor.Findings = [];
        await s.Vm.RunChecksCommand.ExecuteAsync(null);
        Assert.Empty(s.Vm.FindingGroups);
    }

    [Fact]
    public async Task The_launch_status_line_is_shown_only_once_there_is_something_to_say()
    {
        // BUG-023: an empty status line left a blank band under the Check and launch buttons.
        var s = Create();
        var raised = new List<string?>();
        s.Vm.PropertyChanged += (_, e) => raised.Add(e.PropertyName);
        Assert.False(s.Vm.HasLaunchStatus);

        s.Doctor.Findings = [Finding(FindingSeverity.Blocker, "Mod files are missing", FindingAction.CheckFiles)];
        await s.Vm.LaunchCommand.ExecuteAsync(null);

        Assert.True(s.Vm.HasLaunchStatus);
        Assert.Contains(nameof(DiagnosticsViewModel.HasLaunchStatus), raised);
    }

    [Fact]
    public async Task Launch_is_refused_while_a_blocker_is_found()
    {
        var s = Create();
        s.Doctor.Findings = [Finding(FindingSeverity.Blocker, "Mod files are missing", FindingAction.CheckFiles)];

        await s.Vm.LaunchCommand.ExecuteAsync(null);

        Assert.Equal(0, s.Shell.Launches);
        Assert.Contains("Blocked: Mod files are missing", s.Vm.LaunchLines);
        Assert.StartsWith("Not launched", s.Vm.LaunchStatus, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_clean_check_launches_and_backs_up_saves_first_when_asked()
    {
        var s = Create();
        s.Vm.BackupBeforeLaunch = true;

        await s.Vm.LaunchCommand.ExecuteAsync(null);

        Assert.Equal(1, s.Shell.Launches);
        Assert.Equal(SnapshotKind.BeforeLaunch, s.Saves.LastKind);
        Assert.Contains("starting", s.Vm.LaunchStatus, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Changes_during_backup_are_rechecked_before_launch()
    {
        var s = Create();
        s.Vm.BackupBeforeLaunch = true;
        var backup = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        s.Saves.BeforeCreate = () => backup.Task;
        var backups = new BackupsViewModel(s.Active, s.Saves, s.MyMods.Context);
        var launch = s.Vm.LaunchCommand.ExecuteAsync(null);
        try
        {
            Assert.True(s.MyMods.Context.IsBusy);
            Assert.False(backups.BackUpCommand.CanExecute(null));
            Assert.False(s.Vm.RunChecksCommand.CanExecute(null));
            await s.MyMods.Installed.PlanAsync(_ => throw new InvalidOperationException("Planning must wait for the launch gate."));
            Assert.True(s.MyMods.Context.IsBusy);
            Assert.Equal(1, s.Doctor.Checks);
            s.Doctor.Findings = [Finding(FindingSeverity.Blocker, "A mod file changed")];
        }
        finally
        {
            backup.SetResult();
            await launch;
        }

        Assert.Equal(2, s.Doctor.Checks);
        Assert.Equal(0, s.Shell.Launches);
        Assert.Contains("Blocked: A mod file changed", s.Vm.LaunchLines);
        Assert.False(s.MyMods.Context.IsBusy);
    }

    [Fact]
    public async Task An_in_progress_manual_backup_holds_the_launch_gate()
    {
        var s = Create();
        var backups = new BackupsViewModel(s.Active, s.Saves, s.MyMods.Context);
        var pending = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        s.Saves.BeforeCreate = () => pending.Task;
        var backup = backups.BackUpCommand.ExecuteAsync(null);
        try
        {
            Assert.False(s.Vm.LaunchCommand.CanExecute(null));
            await s.Vm.LaunchCommand.ExecuteAsync(null);
            Assert.Equal(0, s.Shell.Launches);
        }
        finally
        {
            pending.SetResult();
            await backup;
        }

        Assert.True(s.Vm.LaunchCommand.CanExecute(null));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_game_start_or_installation_change_during_backup_stops_launch(bool gameStarted)
    {
        var s = Create();
        s.Vm.BackupBeforeLaunch = true;
        s.Saves.BeforeCreate = () =>
        {
            if (gameStarted)
            {
                s.Probe.Running = true;
            }
            else
            {
                s.Active.Switch(s.Active.ActiveInstallation! with { BuildId = "updated" });
            }

            return Task.CompletedTask;
        };

        await s.Vm.LaunchCommand.ExecuteAsync(null);

        Assert.Equal(0, s.Shell.Launches);
        Assert.Equal(gameStarted ? 2 : 1, s.Doctor.Checks);
        Assert.StartsWith("Not launched", s.Vm.LaunchStatus, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_missing_or_replaced_executable_during_backup_stops_launch(bool replace)
    {
        var s = Create();
        s.Vm.BackupBeforeLaunch = true;
        var path = Path.Combine(s.Active.ActiveInstallation!.RootPath,
            GameProfiles.BlackMythWukong.RequiredFiles.First().Replace('\\', Path.DirectorySeparatorChar));
        s.Saves.BeforeCreate = () =>
        {
            if (replace)
            {
                File.WriteAllText(path, "Updated inert test fixture");
            }
            else
            {
                File.Delete(path);
            }

            return Task.CompletedTask;
        };

        await s.Vm.LaunchCommand.ExecuteAsync(null);

        Assert.Equal(0, s.Shell.Launches);
        if (replace)
        {
            Assert.Contains("game build changed", s.Vm.LaunchStatus, StringComparison.Ordinal);
        }
        else
        {
            Assert.Contains(s.Vm.LaunchLines, line => line.StartsWith("Blocked: Missing ", StringComparison.Ordinal));
        }
    }

    [Fact]
    public async Task Checking_shows_progress_and_discards_results_for_the_previous_installation()
    {
        var s = Create();
        var pending = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        s.Doctor.BeforeExamine = () => pending.Task;
        var checks = s.Vm.RunChecksCommand.ExecuteAsync(null);
        try
        {
            Assert.True(s.Vm.IsChecking);
            Assert.Contains("Checking", s.Vm.Summary, StringComparison.Ordinal);
            Assert.False(s.Vm.LaunchCommand.CanExecute(null));
            s.Active.Switch(s.Active.ActiveInstallation! with { Id = Game.Id + 1 });
        }
        finally
        {
            pending.SetResult();
            await checks;
        }

        Assert.False(s.Vm.IsChecking);
        Assert.False(s.Vm.HasReport);
        Assert.Empty(s.Vm.Findings);
    }

    [Fact]
    public async Task Without_a_backup_launch_uses_one_scan()
    {
        var s = Create();

        await s.Vm.LaunchCommand.ExecuteAsync(null);

        Assert.Equal(1, s.Doctor.Checks);
        Assert.Equal(1, s.Shell.Launches);
        Assert.Null(s.Saves.LastKind);
    }

    [Theory]
    [InlineData(FindingSeverity.Info, "No ObsidianMM save snapshot recorded")]
    [InlineData(FindingSeverity.Warning, "Latest ObsidianMM save snapshot is more than a week old")]
    public async Task A_verified_launch_backup_refreshes_the_save_finding(FindingSeverity severity, string backupFinding)
    {
        var path = Path.Combine(_dir, "report.txt");
        var s = Create(path);
        s.Vm.BackupBeforeLaunch = true;
        s.Doctor.Findings =
        [
            Finding(severity, backupFinding, FindingAction.OpenBackups) with { Id = "saves" },
            Finding(FindingSeverity.Warning, "Low space"),
        ];

        s.Saves.BeforeCreate = () =>
        {
            s.Doctor.Findings = [Finding(FindingSeverity.Warning, "Low space")];
            return Task.CompletedTask;
        };

        await s.Vm.LaunchCommand.ExecuteAsync(null);
        await s.Vm.ExportReportCommand.ExecuteAsync(null);

        Assert.Equal(1, s.Shell.Launches);
        Assert.Equal("Low space", Assert.Single(s.Vm.Findings).Title);
        Assert.Contains("1 warning(s), 0 note(s)", s.Vm.Summary, StringComparison.Ordinal);
        var findings = File.ReadAllText(path).Split("Recent log:", StringSplitOptions.None)[0];
        Assert.Contains("Low space", findings, StringComparison.Ordinal);
        Assert.DoesNotContain(backupFinding, findings, StringComparison.Ordinal);
    }

    [Fact]
    public async Task If_saves_cannot_be_backed_up_first_the_game_is_not_launched()
    {
        var s = Create();
        s.Vm.BackupBeforeLaunch = true;
        s.Saves.Fail = true;
        s.Doctor.Findings = [Finding(FindingSeverity.Info, "Your saves have never been backed up") with { Id = "saves" }];

        await s.Vm.LaunchCommand.ExecuteAsync(null);

        Assert.Equal(0, s.Shell.Launches);
        Assert.Contains("could not be backed up", s.Vm.LaunchStatus, StringComparison.Ordinal);
        Assert.Equal("saves", Assert.Single(s.Vm.Findings).Finding.Id);
    }

    [Fact]
    public async Task A_finding_action_opens_the_right_page()
    {
        var s = Create();
        s.Doctor.Findings = [Finding(FindingSeverity.Info, "Old saves", FindingAction.OpenBackups)];
        PageKey? opened = null;
        s.Vm.NavigateRequested += (_, page) => opened = page;
        await s.Vm.RunChecksCommand.ExecuteAsync(null);

        s.Vm.Findings[0].ActCommand.Execute(null);

        Assert.Equal(PageKey.Backups, opened);
        Assert.Equal("Open Backups", s.Vm.Findings[0].ActLabel);
    }

    [Fact]
    public async Task Unused_archives_are_removed_only_after_review()
    {
        var s = Create();
        await s.Vm.MeasureStorageCommand.ExecuteAsync(null);

        Assert.Contains("1 archive(s)", s.Vm.StorageStatus, StringComparison.Ordinal);
        Assert.False(s.Vm.RemoveUnusedCommand.CanExecute(null));

        s.Vm.ReviewCleanupCommand.Execute(null);
        Assert.Single(s.Vm.UnusedLines);
        await s.Vm.RemoveUnusedCommand.ExecuteAsync(null);

        Assert.Equal(new long[] { 7 }, s.Storage.Removed);
        Assert.StartsWith("Removed 1 unused archive(s)", s.Vm.StorageStatus, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_report_is_a_local_redacted_file()
    {
        var path = Path.Combine(_dir, "report.txt");
        var s = Create(path);

        await s.Vm.ExportReportCommand.ExecuteAsync(null);

        var text = File.ReadAllText(path);
        Assert.Contains("diagnostics report", text, StringComparison.Ordinal);
        Assert.Contains("Alpha", text, StringComparison.Ordinal);
        Assert.DoesNotContain(Environment.UserName, text.Replace("<user>", string.Empty, StringComparison.Ordinal), StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Read it before sharing it", s.Vm.ExportStatus, StringComparison.Ordinal);
    }

    [Fact]
    public void The_shell_shows_both_pages_and_follows_finding_actions()
    {
        var s = Create();
        var backups = new BackupsViewModel(new TestActiveGame(Game), s.Saves);
        var shell = new ShellViewModel(new TaskCenterViewModel(), new AppearanceViewModel(new FakeSettingsStore(), new FakeThemeApplier()),
            TestShell.CreateGames(), s.MyMods, null, null, null, null, backups, s.Vm);

        shell.NavigateTo(PageKey.Backups);
        Assert.Same(backups, shell.CurrentPage.Body);
        shell.NavigateTo(PageKey.Diagnostics);
        Assert.Same(s.Vm, shell.CurrentPage.Body);
    }

    // ───────────────────────────── Fakes ─────────────────────────────

    private sealed class FakeProbe : IGameRunningProbe
    {
        public bool Running { get; set; }

        public bool IsRunning(string gameRoot) => Running;
    }

    private sealed class FakeSavePicker(string? result) : ISaveFilePicker
    {
        public string? PickSaveFile(string title, string filter, string suggestedName) => result;
    }

    private sealed class MemoryLog : IAppLog
    {
        private readonly List<string> _lines = [];

        public string Folder => string.Empty;

        public void Write(LogLevel level, string area, string message) => _lines.Add($"{level} [{area}] {LogRedactor.Redact(message, RedactionContext.Current())}");

        public IReadOnlyList<string> ReadRecent(int maxLines) => _lines.TakeLast(maxLines).ToList();
    }

    private sealed class FakeDoctor : IModDoctor
    {
        public List<DoctorFinding> Findings { get; set; } = [];

        public Func<Task>? BeforeExamine { get; set; }

        public int Checks { get; private set; }

        /// <summary>The verification status the last check was given.</summary>
        public VerificationStatus? LastVerification { get; private set; }

        public async Task<DoctorReport> ExamineAsync(LifecycleGame game, KnownInstallation installation, VerificationStatus? verification, CancellationToken cancellationToken)
        {
            Checks++;
            LastVerification = verification;
            if (BeforeExamine is not null)
            {
                await BeforeExamine();
            }

            return new DoctorReport(DateTimeOffset.UtcNow, Findings);
        }
    }

    private sealed class FakeShell : IShellActions
    {
        public int Launches { get; private set; }

        public string? LaunchGame(KnownInstallation installation, GameProfile profile)
        {
            Launches++;
            return null;
        }

        public void OpenFolder(string path)
        {
        }

        public void CopyText(string text)
        {
        }
    }

    private sealed class FakeStorage : IStorageManager
    {
        public List<long> Removed { get; } = [];

        public Task<StorageReport> MeasureAsync(CancellationToken cancellationToken) => Task.FromResult(new StorageReport(
            [new StorageCategory("Mod archives", "All archives.", 2048, 2, true)],
            Removed.Count == 0 ? [new UnusedArchive(7, new string('c', 64), "Old.zip", 1024, @"archives\cc\old.zip", DateTimeOffset.UnixEpoch)] : []));

        public Task<StorageCleanupResult> RemoveUnusedAsync(IReadOnlyCollection<long> archiveIds, CancellationToken cancellationToken)
        {
            Removed.AddRange(archiveIds);
            return Task.FromResult(new StorageCleanupResult(archiveIds.Count, 1024, []));
        }
    }

    internal sealed class FakeSaves : ISaveBackups
    {
        private readonly List<SaveSnapshot> _snapshots = [];

        public string? Problem { get; set; }

        public bool Fail { get; set; }

        public Func<Task>? BeforeCreate { get; set; }

        public DateTimeOffset CreatedUtc { get; set; } = DateTimeOffset.UtcNow;

        public string? LastLabel { get; private set; }

        public SnapshotKind? LastKind { get; private set; }

        public int Restores { get; private set; }

        public bool BackupBeforeLaunch { get; set; }

        public int KeepUnpinned => 10;

        public IReadOnlyList<SaveRoot> Roots(KnownInstallation installation) => [new SaveRoot("game", @"C:\Games\Fixture\b1\Saved\SaveGames", "Game folder", true)];

        public IReadOnlyList<SaveSnapshot> List(KnownInstallation installation) => [.. _snapshots];

        public long CurrentBytes(KnownInstallation installation) => 2048;

        public async Task<SaveSnapshot> CreateAsync(KnownInstallation installation, string label, SnapshotKind kind, CancellationToken cancellationToken)
        {
            if (BeforeCreate is not null)
            {
                await BeforeCreate();
            }

            if (Fail)
            {
                throw new SaveBackupException("The disk is full.");
            }

            (LastLabel, LastKind) = (label, kind);
            var snapshot = new SaveSnapshot(_snapshots.Count + 1, installation.Id, CreatedUtc, label, kind, false, 2, 2048, "f" + _snapshots.Count);
            _snapshots.Insert(0, snapshot);
            return snapshot;
        }

        public Task<SaveRestorePreview> PreviewRestoreAsync(KnownInstallation installation, long snapshotId, CancellationToken cancellationToken) =>
            Task.FromResult(new SaveRestorePreview(_snapshots.Single(s => s.Id == snapshotId), ["game: 1\\a.sav"], [], [],
                Problem is null ? [] : [Problem], []));

        public Task<SaveRestoreResult> RestoreAsync(KnownInstallation installation, SaveRestorePreview approved, CancellationToken cancellationToken)
        {
            Restores++;
            return Task.FromResult(new SaveRestoreResult(true, "Restored.", null));
        }

        public SaveRestoreResult? ResumeInterrupted(KnownInstallation installation) => null;

        public void SetPinned(long snapshotId, bool pinned)
        {
            var index = _snapshots.FindIndex(s => s.Id == snapshotId);
            _snapshots[index] = _snapshots[index] with { Pinned = pinned };
        }

        public void Delete(long snapshotId) => _snapshots.RemoveAll(s => s.Id == snapshotId);
    }
}
