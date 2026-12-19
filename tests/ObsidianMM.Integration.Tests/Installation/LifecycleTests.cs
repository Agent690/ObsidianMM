using System.IO.Compression;
using System.Text;
using ObsidianMM.Core.Classification;
using ObsidianMM.Core.Deployment;
using ObsidianMM.Core.Games;
using ObsidianMM.Core.Installation;
using ObsidianMM.Core.Lifecycle;
using ObsidianMM.Core.Storage;
using ObsidianMM.Core.Updates;
using ObsidianMM.Deployment;
using ObsidianMM.Games;
using ObsidianMM.Games.Classification;
using ObsidianMM.Infrastructure.Archives;
using ObsidianMM.Infrastructure.Installation;
using ObsidianMM.Infrastructure.Storage;
using ObsidianMM.Integration.Tests.Deployment;

namespace ObsidianMM.Integration.Tests.Installation;

/// <summary>
/// Enable, disable, uninstall, reinstall, repair, bulk, Vanilla Mode and undo against a temporary fixture game folder.
/// Mods are installed through the real install pipeline first. The hand-placed <c>UserOwn_P.pak</c> must never change.
/// </summary>
public sealed class LifecycleTests : DeploymentFixture
{
    private const string Unmanaged = DeployRoot + @"\UserOwn_P.pak";
    private const string UnmanagedContent = "installed by hand, not by ObsidianMM";
    private static readonly GameProfile VerifiedProfile = GameProfiles.BlackMythWukong with { AdapterId = "fixture-game", IsVerified = true };

    private readonly SqliteModRepository _mods;
    private readonly SqliteLifecycleHistory _history;
    private readonly FileContentLibrary _library;
    private readonly ArchiveStager _stager;
    private readonly InstallService _installer;

    public LifecycleTests()
    {
        _mods = new SqliteModRepository(Database);
        _history = new SqliteLifecycleHistory(Database);
        _library = new FileContentLibrary(Paths);
        _stager = new ArchiveStager(Paths, new NoOpScanner("fixture"));
        _installer = new InstallService(_library, _stager, new UnrealPackageClassifier(), Coordinator(), new ConflictScanner(Store), _mods,
            new SqliteInstallSettingsStore(Database), Paths, _history);
        _mods.CleanupOrphans();
    }

    private ModLifecycleService Lifecycle(IFaultInjector? faults = null) => new(_library, _stager, Coordinator(faults), _mods, _history, Paths);

    private LifecycleGame Game(GameProfile? profile = null) => new(Installation.Id, GameRoot, profile ?? VerifiedProfile);

    private async Task<long> Install(string name, params (string Path, string Content)[] entries)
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

        var session = await _installer.PrepareAsync(zip, new InstallTargetGame(Installation.Id, GameRoot, "b1", VerifiedProfile), CancellationToken.None);
        var preview = _installer.Preview(session, [], []);
        _installer.Install(preview, preview.Approval!);
        return preview.Registration!.ModVersionId;
    }

    private async Task<LifecycleResult> Run(LifecycleAction action, params long[] ids)
    {
        var lifecycle = Lifecycle();
        var plan = await lifecycle.PlanAsync(Game(), action, ids, CancellationToken.None);
        Assert.True(plan.CanApply, string.Join(" ", plan.Blockers.Concat(plan.Changes.Select(c => c.Refusal ?? c.Skip ?? string.Empty))));
        return await lifecycle.ApplyAsync(plan, CancellationToken.None);
    }

    private InstalledMod Mod(long id) => _mods.ListInstalled(Installation.Id).Single(m => m.ModVersionId == id);

    private string Read(string name) => File.ReadAllText(Full($@"{DeployRoot}\{name}"));

    private bool Exists(string name) => File.Exists(Full($@"{DeployRoot}\{name}"));

    private int StagingFolders() => Directory.Exists(Paths.StagingDirectory) ? Directory.GetDirectories(Paths.StagingDirectory).Length : 0;

    // ───────────────────────────── Enable / disable / uninstall / reinstall ─────────────────────────────

    // BUG-045: installed mods show a tidy name, for new installs and for names stored by an earlier build.

    [Fact]
    public async Task A_nexus_download_installs_under_a_tidy_name()
    {
        var id = await Install("Wukong_Gun_Mod_0.11.1_1586_0.11.1_2026-12-01T16-09Z_DjwWjVVWX.zip", ("Gun_P.pak", "gun"));

        Assert.Equal("Wukong Gun Mod 0.11.1", Mod(id).Name);
    }

    [Fact]
    public async Task A_name_stored_by_an_earlier_build_is_shown_tidy_and_left_unchanged_in_storage()
    {
        var id = await Install("Gun.zip", ("Gun_P.pak", "gun"));
        const string Stored = "Wukong Gun Mod 0.11.1 1586 0.11.1 2026-12-01T16-09Z DjwWjVVWX";
        using (var connection = Database.Open())
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "UPDATE Mods SET name = $n WHERE id = (SELECT mod_id FROM ModVersions WHERE id = $v);";
            command.Parameters.AddWithValue("$n", Stored);
            command.Parameters.AddWithValue("$v", id);
            command.ExecuteNonQuery();
        }

        Assert.Equal("Wukong Gun Mod 0.11.1", Mod(id).Name);
        using var check = Database.Open();
        using var read = check.CreateCommand();
        read.CommandText = "SELECT name FROM Mods WHERE id = (SELECT mod_id FROM ModVersions WHERE id = $v);";
        read.Parameters.AddWithValue("$v", id);
        Assert.Equal(Stored, (string?)read.ExecuteScalar());
    }

    // BUG-032: the file change and the mod's on/off state were saved separately. A crash between them left the database
    // saying "on" with the files gone (Mod Doctor then offered a Repair that undid the Disable), or the reverse for Enable.

    private async Task CrashAfterTheFilesAreCommitted(LifecycleAction action, long id, int commit = 1)
    {
        var lifecycle = Lifecycle(new AfterCommit(commit, () => throw new SimulatedCrashException(FaultPoint.AfterDatabaseCommit, commit)));
        var plan = await lifecycle.PlanAsync(Game(), action, [id], CancellationToken.None);
        Assert.True(plan.CanApply);
        await Assert.ThrowsAsync<SimulatedCrashException>(() => lifecycle.ApplyAsync(plan, CancellationToken.None));

        // Next start: recovery finishes the committed change.
        Coordinator().Recover();
    }

    [Fact]
    public async Task A_crash_right_after_disabling_leaves_the_mod_off_with_its_files_gone()
    {
        var id = await Install("Cool.zip", ("Cool_P.pak", "cool"));

        await CrashAfterTheFilesAreCommitted(LifecycleAction.Disable, id);

        Assert.False(Exists("Cool_P.pak"));
        Assert.False(Mod(id).Enabled);
    }

    [Fact]
    public async Task A_crash_right_after_enabling_leaves_the_mod_on_with_its_files_in_place()
    {
        var id = await Install("Cool.zip", ("Cool_P.pak", "cool"));
        await Run(LifecycleAction.Disable, id);

        await CrashAfterTheFilesAreCommitted(LifecycleAction.Enable, id);

        Assert.Equal("cool", Read("Cool_P.pak"));
        Assert.True(Mod(id).Enabled);
    }

    // Follow-up to BUG-032: Uninstall, Reinstall and undoing an uninstall saved the on/off state after the files too.

    [Fact]
    public async Task A_crash_right_after_uninstalling_never_leaves_the_mod_on_with_its_files_gone()
    {
        var id = await Install("Cool.zip", ("Cool_P.pak", "cool"));

        await CrashAfterTheFilesAreCommitted(LifecycleAction.Uninstall, id);

        Assert.False(Exists("Cool_P.pak"));
        Assert.DoesNotContain(_mods.ListInstalled(Installation.Id), m => m.ModVersionId == id && m.Enabled);
    }

    [Fact]
    public async Task A_crash_while_reinstalling_after_the_removal_leaves_the_mod_off()
    {
        var id = await Install("Cool.zip", ("Cool_P.pak", "cool"));

        await CrashAfterTheFilesAreCommitted(LifecycleAction.Reinstall, id, commit: 1);

        Assert.False(Exists("Cool_P.pak"));
        Assert.False(Mod(id).Enabled);
    }

    [Fact]
    public async Task A_crash_right_after_reinstalling_leaves_the_mod_on_with_its_files_in_place()
    {
        var id = await Install("Cool.zip", ("Cool_P.pak", "cool"));

        await CrashAfterTheFilesAreCommitted(LifecycleAction.Reinstall, id, commit: 2);

        Assert.Equal("cool", Read("Cool_P.pak"));
        Assert.True(Mod(id).Enabled);
    }

    [Fact]
    public async Task A_crash_right_after_undoing_an_uninstall_leaves_the_mod_on_with_its_files_in_place()
    {
        var id = await Install("Cool.zip", ("Cool_P.pak", "cool"));
        await Run(LifecycleAction.Uninstall, id);
        var lifecycle = Lifecycle(new CrashAt(FaultPoint.AfterDatabaseCommit));
        var undo = await lifecycle.PlanUndoAsync(Game(), CancellationToken.None);
        Assert.True(undo.CanApply);

        await Assert.ThrowsAsync<SimulatedCrashException>(() => lifecycle.ApplyAsync(undo, CancellationToken.None));
        Coordinator().Recover();

        Assert.Equal("cool", Read("Cool_P.pak"));
        Assert.True(Assert.Single(_mods.ListInstalled(Installation.Id)).Enabled);
    }

    [Fact]
    public async Task After_a_crash_while_disabling_a_repair_never_puts_the_mod_back()
    {
        var id = await Install("Cool.zip", ("Cool_P.pak", "cool"));
        await CrashAfterTheFilesAreCommitted(LifecycleAction.Disable, id);

        var repair = await Lifecycle().PlanAsync(Game(), LifecycleAction.Repair, [id], CancellationToken.None);

        Assert.DoesNotContain(repair.Changes, c => c.Action == LifecycleAction.Repair && c.Refusal is null && c.Skip is null);
        Assert.False(Exists("Cool_P.pak"));
    }

    // BUG-039: Reinstall previewed only the removal; the files it put back came from a plan built later and never shown.

    [Fact]
    public async Task The_reinstall_preview_lists_the_files_it_will_put_back()
    {
        var id = await Install("Cool.zip", ("Cool_P.pak", "cool"));

        var plan = await Lifecycle().PlanAsync(Game(), LifecycleAction.Reinstall, [id], CancellationToken.None);

        var change = Assert.Single(plan.Changes);
        var file = Assert.Single(change.Files);
        Assert.EndsWith("Cool_P.pak", file.RelativePath, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(change.Notes, n => n.Contains("Cool_P.pak", StringComparison.OrdinalIgnoreCase));
        await Lifecycle().ApplyAsync(plan, CancellationToken.None); // releases the preview's staging
    }

    [Fact]
    public async Task Reinstall_puts_back_only_what_the_preview_showed()
    {
        var id = await Install("Cool.zip", ("Cool_P.pak", "cool"));
        var lifecycle = Lifecycle();
        var plan = await lifecycle.PlanAsync(Game(), LifecycleAction.Reinstall, [id], CancellationToken.None);
        var change = Assert.Single(plan.Changes);

        // What gets applied no longer matches what was shown (here: a different expected content for the file).
        var shown = change.Files.Select(f => f with { Sha256 = new string('0', 64) }).ToList();
        var result = await lifecycle.ApplyAsync(plan with { Changes = [change with { Files = shown }] }, CancellationToken.None);

        Assert.False(result.AllSucceeded);
        Assert.False(Exists("Cool_P.pak"));
        Assert.False(Mod(id).Enabled);
    }

    [Fact]
    public async Task Reinstall_still_works_when_nothing_changed_since_the_preview()
    {
        var id = await Install("Cool.zip", ("Cool_P.pak", "cool"));

        var result = await Run(LifecycleAction.Reinstall, id);

        Assert.True(result.AllSucceeded);
        Assert.Equal("cool", Read("Cool_P.pak"));
        Assert.True(Mod(id).Enabled);
    }

    [Fact]
    public async Task Disable_removes_files_but_keeps_registration_and_archive_then_enable_restores_them()
    {
        var id = await Install("Cool.zip", ("Cool_P.pak", "cool"));

        var disabled = await Run(LifecycleAction.Disable, id);

        Assert.True(disabled.AllSucceeded);
        Assert.False(Exists("Cool_P.pak"));
        Assert.False(Mod(id).Enabled);
        Assert.Equal(1, Mod(id).FileCount);
        Assert.Equal(ArchiveIntegrity.Verified, _library.Verify(_mods.GetArchive(id)));
        Assert.Equal(0, OwnerRows());

        var enabled = await Run(LifecycleAction.Enable, id);

        Assert.True(enabled.AllSucceeded);
        Assert.Equal("cool", Read("Cool_P.pak"));
        Assert.True(Mod(id).Enabled);
        Assert.Equal(1, OwnerRows());
        Assert.Equal(0, StagingFolders());
        Assert.Equal(UnmanagedContent, File.ReadAllText(Full(Unmanaged)));
    }

    [Fact]
    public async Task Uninstall_removes_files_and_registration_but_keeps_the_library_archive()
    {
        var id = await Install("Cool.zip", ("Cool_P.pak", "cool"));
        var archive = _mods.GetArchive(id);

        var result = await Run(LifecycleAction.Uninstall, id);

        Assert.True(result.AllSucceeded);
        Assert.False(Exists("Cool_P.pak"));
        Assert.Empty(_mods.ListInstalled(Installation.Id));
        Assert.Equal(ArchiveIntegrity.Verified, _library.Verify(archive));
        Assert.Equal(UnmanagedContent, File.ReadAllText(Full(Unmanaged)));
    }

    [Fact]
    public async Task Uninstalling_a_disabled_mod_changes_nothing_on_disk()
    {
        var id = await Install("Cool.zip", ("Cool_P.pak", "cool"));
        await Run(LifecycleAction.Disable, id);
        var before = Snapshot();

        var plan = await Lifecycle().PlanAsync(Game(), LifecycleAction.Uninstall, [id], CancellationToken.None);
        Assert.Null(Assert.Single(plan.Changes).Plan);
        await Lifecycle().ApplyAsync(plan, CancellationToken.None);

        AssertSameFolder(before, Snapshot());
        Assert.Empty(_mods.ListInstalled(Installation.Id));
    }

    [Fact]
    public async Task Reinstall_deploys_the_files_again_from_the_library()
    {
        var id = await Install("Io.zip", ("Io_P.pak", "p"), ("Io_P.utoc", "t"), ("Io_P.ucas", "c"));

        var result = await Run(LifecycleAction.Reinstall, id);

        Assert.True(result.AllSucceeded, string.Join(" ", result.Outcomes.Select(o => o.Message)));
        Assert.Equal("p", Read("Io_P.pak"));
        Assert.Equal("c", Read("Io_P.ucas"));
        Assert.True(Mod(id).Enabled);
        Assert.Equal(3, OwnerRows());
    }

    [Fact]
    public async Task Already_disabled_mod_is_skipped_not_failed()
    {
        var id = await Install("Cool.zip", ("Cool_P.pak", "cool"));
        await Run(LifecycleAction.Disable, id);

        var plan = await Lifecycle().PlanAsync(Game(), LifecycleAction.Disable, [id], CancellationToken.None);

        Assert.False(plan.CanApply);
        Assert.Equal("Already disabled.", Assert.Single(plan.Changes).Skip);
    }

    [Fact]
    public async Task Enable_refuses_when_the_library_copy_is_gone()
    {
        var id = await Install("Cool.zip", ("Cool_P.pak", "cool"));
        await Run(LifecycleAction.Disable, id);
        var stored = Path.Combine(Paths.LibraryRoot, _mods.GetArchive(id).RelativePath);
        File.SetAttributes(stored, FileAttributes.Normal);
        File.Delete(stored);

        var plan = await Lifecycle().PlanAsync(Game(), LifecycleAction.Enable, [id], CancellationToken.None);

        Assert.False(plan.CanApply);
        Assert.Contains("library copy", Assert.Single(plan.Changes).Refusal, StringComparison.Ordinal);
        Assert.False(Exists("Cool_P.pak"));
    }

    // ───────────────────────────── Shared ownership ─────────────────────────────

    [Fact]
    public async Task Shared_file_stays_until_its_last_owner_is_disabled()
    {
        var a = await Install("A.zip", ("Shared_P.pak", "same"), ("A_P.pak", "a"));
        var b = await Install("B.zip", ("Shared_P.pak", "same"), ("B_P.pak", "b"));
        Assert.Equal(4, OwnerRows());

        var disableA = await Lifecycle().PlanAsync(Game(), LifecycleAction.Disable, [a], CancellationToken.None);
        Assert.Contains(disableA.Changes[0].Plan!.Steps, s => s.Action == StepAction.RemoveOwner && s.RelativePath.EndsWith("Shared_P.pak", StringComparison.Ordinal));
        await Lifecycle().ApplyAsync(disableA, CancellationToken.None);

        Assert.True(Exists("Shared_P.pak"));
        Assert.False(Exists("A_P.pak"));

        await Run(LifecycleAction.Disable, b);
        Assert.False(Exists("Shared_P.pak"));
        Assert.Equal(0, OwnerRows());

        await Run(LifecycleAction.Enable, a);
        await Run(LifecycleAction.Enable, b);
        Assert.Equal("same", Read("Shared_P.pak"));
        Assert.Equal(4, OwnerRows());
    }

    [Fact]
    public async Task Bulk_disable_of_two_mods_sharing_a_file_removes_it_and_leaves_no_orphan_owner()
    {
        var a = await Install("A.zip", ("Shared_P.pak", "same"));
        var b = await Install("B.zip", ("Shared_P.pak", "same"));

        var result = await Run(LifecycleAction.Disable, a, b);

        Assert.True(result.AllSucceeded);
        Assert.Equal(2, result.Outcomes.Count);
        Assert.False(Exists("Shared_P.pak"));
        Assert.Equal(0, OwnerRows());
    }

    [Fact]
    public async Task Bulk_enable_of_two_mods_sharing_a_file_writes_it_once_with_two_owners()
    {
        var a = await Install("A.zip", ("Shared_P.pak", "same"));
        var b = await Install("B.zip", ("Shared_P.pak", "same"));
        await Run(LifecycleAction.Disable, a, b);

        var result = await Run(LifecycleAction.Enable, a, b);

        Assert.True(result.AllSucceeded, string.Join(" ", result.Outcomes.Select(o => o.Message)));
        Assert.Equal("same", Read("Shared_P.pak"));
        Assert.Equal(2, OwnerRows());
    }

    [Fact]
    public async Task Bulk_run_reports_partial_results()
    {
        var a = await Install("A.zip", ("A_P.pak", "a"));
        var b = await Install("B.zip", ("B_P.pak", "b"));
        await Run(LifecycleAction.Disable, a, b);
        File.WriteAllText(Full($@"{DeployRoot}\B_P.pak"), "someone else's file"); // B can no longer be enabled

        var plan = await Lifecycle().PlanAsync(Game(), LifecycleAction.Enable, [a, b], CancellationToken.None);
        Assert.True(plan.CanApply);
        Assert.NotNull(plan.Changes.Single(c => c.Mod.ModVersionId == b).Refusal);
        var result = await Lifecycle().ApplyAsync(plan, CancellationToken.None);

        Assert.True(Mod(a).Enabled);
        Assert.False(Mod(b).Enabled);
        Assert.Equal("someone else's file", Read("B_P.pak"));
        Assert.Single(result.Outcomes);
    }

    [Fact]
    public async Task Running_game_stops_a_bulk_run_before_anything_changes()
    {
        var a = await Install("A.zip", ("A_P.pak", "a"));
        var b = await Install("B.zip", ("B_P.pak", "b"));
        var plan = await Lifecycle().PlanAsync(Game(), LifecycleAction.Disable, [a, b], CancellationToken.None);
        var before = Snapshot();
        Probe.Running = true;

        var result = await Lifecycle().ApplyAsync(plan, CancellationToken.None);

        Assert.True(result.Stopped);
        Assert.All(result.Outcomes, o => Assert.False(o.Succeeded));
        AssertSameFolder(before, Snapshot());
        Assert.True(Mod(a).Enabled);
        Assert.True(Mod(b).Enabled);
    }

    [Fact]
    public async Task Installed_files_read_at_once_are_the_same_as_reading_each_mod()
    {
        // S09: one query for all installed mods instead of one per mod; disabled mods are included, others' files are not.
        var ids = await FourMods();
        await Lifecycle().ApplyAsync(await Lifecycle().PlanAsync(Game(), LifecycleAction.Disable, [ids[1]], CancellationToken.None), CancellationToken.None);
        var pending = _mods.RegisterPending(Installation.Id, "Never installed", _mods.GetArchive(ids[0]), "x.zip",
            [new TargetFile("X_P.pak", @"b1\Content\Paks\~mods\X_P.pak", new string('0', 64), 1)]);

        var all = _mods.GetInstalledFiles(Installation.Id);

        Assert.Equal(ids.Order(), all.Keys.Order());
        Assert.DoesNotContain(pending.ModVersionId, all.Keys);
        Assert.All(ids, id => Assert.Equal(_mods.GetFiles(id), all[id]));
    }

    // ───────────────────────────── S06: every stop point of a partial bulk run ─────────────────────────────

    public static TheoryData<int> StopBeforeMod => new() { 1, 2, 3, 4 };

    private async Task<long[]> FourMods() =>
    [
        await Install("A.zip", ("A_P.pak", "a")), await Install("B.zip", ("B_P.pak", "b")),
        await Install("C.zip", ("C_P.pak", "c")), await Install("D.zip", ("D_P.pak", "d")),
    ];

    /// <summary>Checks a run of four disables that stopped before mod <paramref name="stopAt"/>, then that Undo restores exactly what changed.</summary>
    private async Task AssertStoppedBefore(int stopAt, long[] ids, LifecycleResult result)
    {
        var changed = stopAt - 1;
        Assert.True(result.Stopped);
        Assert.Equal(4, result.Outcomes.Count);
        Assert.Equal(changed, result.Outcomes.Count(o => o.Succeeded));
        Assert.False(result.Outcomes[changed].Succeeded);                     // the change that stopped the run
        Assert.Equal(4 - stopAt, result.Outcomes.Count(o => o.NotAttempted)); // the rest were not tried
        Assert.Equal(ids.Take(changed), ids.Where(id => !Mod(id).Enabled));
        Assert.StartsWith($"{changed} of 4 changed", result.Summary, StringComparison.Ordinal);
        if (changed == 0)
        {
            Assert.DoesNotContain("Undo", result.Summary, StringComparison.Ordinal);
            return;
        }

        Assert.Contains(changed == 1 ? "Undo restores it." : $"Undo restores all {changed}.", result.Summary, StringComparison.Ordinal);
        var undo = await Lifecycle().PlanUndoAsync(Game(), CancellationToken.None);
        Assert.True((await Lifecycle().ApplyAsync(undo, CancellationToken.None)).AllSucceeded);
        Assert.All(ids, id => Assert.True(Mod(id).Enabled));
        Assert.All(new[] { "A_P.pak", "B_P.pak", "C_P.pak", "D_P.pak" }, f => Assert.True(Exists(f)));
    }

    [Theory]
    [MemberData(nameof(StopBeforeMod))]
    public async Task A_bulk_run_stopped_because_the_game_started_says_what_changed_and_undo_restores_exactly_that(int stopAt)
    {
        var ids = await FourMods();
        var lifecycle = Lifecycle(new AfterCommit(stopAt - 1, () => Probe.Running = true));
        var plan = await lifecycle.PlanAsync(Game(), LifecycleAction.Disable, ids, CancellationToken.None);
        Probe.Running = stopAt == 1;

        var result = await lifecycle.ApplyAsync(plan, CancellationToken.None);
        Probe.Running = false;

        await AssertStoppedBefore(stopAt, ids, result);
    }

    [Theory]
    [MemberData(nameof(StopBeforeMod))]
    public async Task A_cancelled_bulk_run_keeps_what_changed_undoable(int stopAt)
    {
        var ids = await FourMods();
        using var cancel = new CancellationTokenSource();
        var lifecycle = Lifecycle(new AfterCommit(stopAt - 1, cancel.Cancel));
        var plan = await lifecycle.PlanAsync(Game(), LifecycleAction.Disable, ids, CancellationToken.None);
        if (stopAt == 1)
        {
            await cancel.CancelAsync();
        }

        var result = await lifecycle.ApplyAsync(plan, cancel.Token);

        Assert.Contains("ancel", result.Outcomes[stopAt - 1].Message, StringComparison.Ordinal);
        await AssertStoppedBefore(stopAt, ids, result);
    }

    [Fact]
    public async Task A_change_that_could_not_be_undone_stops_the_run_and_says_it_needs_review()
    {
        var ids = await FourMods();
        var lifecycle = Lifecycle(new SpoilSecondUndo(Full($@"{DeployRoot}\B_P.pak")));
        var plan = await lifecycle.PlanAsync(Game(), LifecycleAction.Disable, ids.Take(3).ToArray(), CancellationToken.None);

        var result = await lifecycle.ApplyAsync(plan, CancellationToken.None);

        Assert.True(result.Stopped);
        Assert.Equal(new[] { true, false, false }, result.Outcomes.Select(o => o.Succeeded));
        Assert.True(result.Outcomes[2].NotAttempted);
        Assert.StartsWith("1 of 3 changed", result.Summary, StringComparison.Ordinal);
        Assert.Contains("Diagnostics", result.Summary, StringComparison.Ordinal); // nothing else can change until it is reviewed
        Assert.Equal(new[] { ids[0] }, _history.LastUndoable(Installation.Id)!.ModVersionIds); // after the review, Undo restores A
    }

    /// <summary>Runs <paramref name="action"/> once, after the <paramref name="commits"/>-th change in the run is committed.</summary>
    private sealed class AfterCommit(int commits, Action action) : IFaultInjector
    {
        private int _seen;

        public void Hit(FaultPoint point, int seq)
        {
            if (point == FaultPoint.AfterDatabaseCommit && ++_seen == commits)
            {
                action();
            }
        }
    }

    /// <summary>
    /// In the second change, right after its file is deleted, another program puts a different file there and the step
    /// fails. The undo then finds a file it did not write, so it cannot safely put the old one back: review is needed.
    /// </summary>
    private sealed class SpoilSecondUndo(string target) : IFaultInjector
    {
        private int _commits;
        private bool _done;

        public void Hit(FaultPoint point, int seq)
        {
            if (point == FaultPoint.AfterDatabaseCommit)
            {
                _commits++;
            }
            else if (point == FaultPoint.AfterMove && _commits == 1 && !_done)
            {
                _done = true;
                File.WriteAllText(target, "put there by another program");
                throw new IOException("Simulated failure after the file was removed.");
            }
        }
    }

    [Fact]
    public async Task Bulk_run_refuses_a_change_that_no_longer_matches_its_preview()
    {
        // S01 / RISK-002. B shares a file with C, so the preview for "disable A and B" keeps that file.
        var a = await Install("A.zip", ("A_P.pak", "a"));
        var b = await Install("B.zip", ("Shared_P.pak", "same"));
        var c = await Install("C.zip", ("Shared_P.pak", "same"));
        var lifecycle = Lifecycle();
        var plan = await lifecycle.PlanAsync(Game(), LifecycleAction.Disable, [a, b], CancellationToken.None);
        var previewB = plan.Changes.Single(ch => ch.Mod.ModVersionId == b).Plan!;
        Assert.All(previewB.Steps, s => Assert.Equal(StepAction.RemoveOwner, s.Action));

        // Something else changes after the preview: C is disabled, so B would now be the file's last owner.
        Assert.True((await Run(LifecycleAction.Disable, c)).AllSucceeded);
        var result = await lifecycle.ApplyAsync(plan, CancellationToken.None);

        Assert.True(Exists("Shared_P.pak")); // the preview promised to keep it, so it is not deleted
        Assert.True(Mod(b).Enabled);
        Assert.False(result.Outcomes[^1].Succeeded);
        Assert.Contains("preview", result.Outcomes[^1].Message, StringComparison.OrdinalIgnoreCase);
        Assert.True(result.Stopped);
        Assert.False(Mod(a).Enabled); // A still matched its preview and was disabled
    }

    // ───────────────────────────── Repair ─────────────────────────────

    [Fact]
    public async Task Integrity_check_finds_missing_and_changed_files_and_repair_fixes_them_with_review()
    {
        var id = await Install("Io.zip", ("Io_P.pak", "p"), ("Io_P.utoc", "t"), ("Io_P.ucas", "c"));
        File.Delete(Full($@"{DeployRoot}\Io_P.utoc"));
        File.WriteAllText(Full($@"{DeployRoot}\Io_P.ucas"), "edited");

        var checks = Lifecycle().CheckIntegrity(Game());
        Assert.Equal(FileHealth.Missing, checks.Single(c => c.File.TargetRelativePath.EndsWith(".utoc", StringComparison.Ordinal)).Health);
        Assert.Equal(FileHealth.Changed, checks.Single(c => c.File.TargetRelativePath.EndsWith(".ucas", StringComparison.Ordinal)).Health);

        var plan = await Lifecycle().PlanAsync(Game(), LifecycleAction.Repair, [id], CancellationToken.None);
        var change = Assert.Single(plan.Changes);
        Assert.Equal(2, change.Plan!.FilesRestored);
        Assert.Contains(change.Notes, n => n.Contains("changed outside ObsidianMM", StringComparison.Ordinal));
        Assert.Equal("edited", Read("Io_P.ucas")); // planning changed nothing

        var result = await Lifecycle().ApplyAsync(plan, CancellationToken.None);

        Assert.True(result.AllSucceeded);
        Assert.Equal("t", Read("Io_P.utoc"));
        Assert.Equal("c", Read("Io_P.ucas"));
        Assert.All(Lifecycle().CheckIntegrity(Game()), c => Assert.Equal(FileHealth.Ok, c.Health));
        Assert.Contains(Directory.GetFiles(Paths.BackupsDirectory, "*.bak", SearchOption.AllDirectories), b => File.ReadAllText(b) == "edited");
        Assert.Equal(UnmanagedContent, File.ReadAllText(Full(Unmanaged)));
    }

    [Fact]
    public async Task Repair_of_an_intact_mod_is_skipped()
    {
        var id = await Install("Cool.zip", ("Cool_P.pak", "cool"));

        var plan = await Lifecycle().PlanAsync(Game(), LifecycleAction.Repair, [id], CancellationToken.None);

        Assert.False(plan.CanApply);
        Assert.Equal("All files are as installed.", Assert.Single(plan.Changes).Skip);
    }

    // ───────────────────────────── Vanilla Mode ─────────────────────────────

    [Fact]
    public async Task Vanilla_mode_disables_managed_mods_only_and_restores_exactly_those()
    {
        var a = await Install("A.zip", ("A_P.pak", "a"));
        var b = await Install("B.zip", ("B_P.pak", "b"));
        var c = await Install("C.zip", ("C_P.pak", "c"));
        await Run(LifecycleAction.Disable, c);

        var on = await Lifecycle().PlanVanillaAsync(Game(), true, CancellationToken.None);
        await Lifecycle().ApplyAsync(on, CancellationToken.None);

        Assert.True(Lifecycle().IsVanilla(Game()));
        Assert.False(Exists("A_P.pak") || Exists("B_P.pak") || Exists("C_P.pak"));
        Assert.Equal(UnmanagedContent, File.ReadAllText(Full(Unmanaged)));
        Assert.Equal(new[] { a, b }, _history.GetVanillaSet(Installation.Id)!.Order());

        var off = await Lifecycle().PlanVanillaAsync(Game(), false, CancellationToken.None);
        await Lifecycle().ApplyAsync(off, CancellationToken.None);

        Assert.False(Lifecycle().IsVanilla(Game()));
        Assert.True(Mod(a).Enabled && Mod(b).Enabled);
        Assert.False(Mod(c).Enabled); // it was disabled before Vanilla Mode, so it stays disabled
        Assert.Equal(UnmanagedContent, File.ReadAllText(Full(Unmanaged)));
    }

    [Fact]
    public async Task Vanilla_mode_cannot_be_turned_on_twice()
    {
        await Install("A.zip", ("A_P.pak", "a"));
        await Lifecycle().ApplyAsync(await Lifecycle().PlanVanillaAsync(Game(), true, CancellationToken.None), CancellationToken.None);

        var again = await Lifecycle().PlanVanillaAsync(Game(), true, CancellationToken.None);

        Assert.False(again.CanApply);
    }

    // ───────────────────────────── Undo ─────────────────────────────

    [Fact]
    public async Task Undo_install_uninstalls_the_mod()
    {
        await Install("Cool.zip", ("Cool_P.pak", "cool"));

        var undo = await Lifecycle().PlanUndoAsync(Game(), CancellationToken.None);
        await Lifecycle().ApplyAsync(undo, CancellationToken.None);

        Assert.False(Exists("Cool_P.pak"));
        Assert.Empty(_mods.ListInstalled(Installation.Id));
        Assert.Null(_history.LastUndoable(Installation.Id));
    }

    [Fact]
    public async Task Undo_disable_enables_again()
    {
        var id = await Install("Cool.zip", ("Cool_P.pak", "cool"));
        await Run(LifecycleAction.Disable, id);

        var undo = await Lifecycle().PlanUndoAsync(Game(), CancellationToken.None);
        Assert.Equal("Undo disable", undo.Title);
        await Lifecycle().ApplyAsync(undo, CancellationToken.None);

        Assert.True(Mod(id).Enabled);
        Assert.Equal("cool", Read("Cool_P.pak"));
        Assert.Equal(HistoryKind.Install, _history.LastUndoable(Installation.Id)!.Kind); // next undo goes one step further back
    }

    [Fact]
    public async Task Undo_uninstall_registers_and_deploys_the_mod_again_from_the_library()
    {
        var id = await Install("Cool.zip", ("Cool_P.pak", "cool"));
        await Run(LifecycleAction.Uninstall, id);
        Assert.Empty(_mods.ListInstalled(Installation.Id));

        var undo = await Lifecycle().PlanUndoAsync(Game(), CancellationToken.None);
        Assert.Single(undo.Restores);
        var result = await Lifecycle().ApplyAsync(undo, CancellationToken.None);

        Assert.True(result.AllSucceeded, string.Join(" ", result.Outcomes.Select(o => o.Message)));
        var mod = Assert.Single(_mods.ListInstalled(Installation.Id));
        Assert.True(mod.Enabled);
        Assert.Equal("Cool", mod.Name);
        Assert.Equal("cool", Read("Cool_P.pak"));
        Assert.Equal(1, OwnerRows());
    }

    // BUG-049: seen on the owner's PC. Undoing an uninstall put the mod last in the load order and dropped the owner's
    // "works in game" record, because the restored mod is a new registration.

    [Fact]
    public async Task Undo_uninstall_puts_the_mod_back_in_its_place_in_the_load_order()
    {
        await Install("A.zip", ("A_P.pak", "a"));
        var b = await Install("B.zip", ("B_P.pak", "b"));
        await Install("C.zip", ("C_P.pak", "c"));
        await Run(LifecycleAction.Uninstall, b);

        var undo = await Lifecycle().PlanUndoAsync(Game(), CancellationToken.None);
        var result = await Lifecycle().ApplyAsync(undo, CancellationToken.None);

        Assert.True(result.AllSucceeded, string.Join(" ", result.Outcomes.Select(o => o.Message)));
        Assert.Equal(new[] { "A", "B", "C" }, _mods.ListInstalled(Installation.Id).Select(m => m.Name));
    }

    [Fact]
    public async Task Undo_uninstall_keeps_the_owners_works_in_game_record()
    {
        var updates = new SqliteUpdateStore(Database);
        var id = await Install("Cool.zip", ("Cool_P.pak", "cool"));
        updates.Record(id, Installation.Id, "21393610", CompatibilityState.Tested, "owner");
        var before = Assert.Single(updates.ListLatest(Installation.Id));
        await Run(LifecycleAction.Uninstall, id);

        var undo = await Lifecycle().PlanUndoAsync(Game(), CancellationToken.None);
        await Lifecycle().ApplyAsync(undo, CancellationToken.None);

        var restored = Assert.Single(_mods.ListInstalled(Installation.Id));
        var record = Assert.Single(updates.ListLatest(Installation.Id));
        Assert.Equal(before with { ModVersionId = restored.ModVersionId }, record);
    }

    [Fact]
    public async Task Undo_uninstall_from_an_older_build_without_these_details_still_puts_the_mod_back()
    {
        await Install("A.zip", ("A_P.pak", "a"));
        var b = await Install("B.zip", ("B_P.pak", "b"));
        await Install("C.zip", ("C_P.pak", "c"));
        await Run(LifecycleAction.Uninstall, b);
        using (var connection = Database.Open())
        using (var command = connection.CreateCommand())
        {
            // An entry written before BUG-049 has neither field.
            command.CommandText = "UPDATE LifecycleHistory SET payload = json_remove(payload, '$.snapshots[0].sortOrder', '$.snapshots[0].evidence');";
            command.ExecuteNonQuery();
        }

        var undo = await Lifecycle().PlanUndoAsync(Game(), CancellationToken.None);
        var result = await Lifecycle().ApplyAsync(undo, CancellationToken.None);

        Assert.True(result.AllSucceeded, string.Join(" ", result.Outcomes.Select(o => o.Message)));
        Assert.Equal(new[] { "A", "C", "B" }, _mods.ListInstalled(Installation.Id).Select(m => m.Name));
        Assert.Equal("b", Read("B_P.pak"));
    }

    [Fact]
    public async Task Undo_vanilla_mode_restores_the_mods()
    {
        var a = await Install("A.zip", ("A_P.pak", "a"));
        await Lifecycle().ApplyAsync(await Lifecycle().PlanVanillaAsync(Game(), true, CancellationToken.None), CancellationToken.None);

        await Lifecycle().ApplyAsync(await Lifecycle().PlanUndoAsync(Game(), CancellationToken.None), CancellationToken.None);

        Assert.True(Mod(a).Enabled);
        Assert.False(Lifecycle().IsVanilla(Game()));
    }

    [Fact]
    public async Task Nothing_to_undo_is_reported()
    {
        var plan = await Lifecycle().PlanUndoAsync(Game(), CancellationToken.None);

        Assert.False(plan.CanApply);
        Assert.Contains("nothing to undo", plan.Blockers[0], StringComparison.Ordinal);
    }

    // ───────────────────────────── Gates ─────────────────────────────

    [Fact]
    public async Task Unverified_game_blocks_changes_to_its_folder()
    {
        var id = await Install("Cool.zip", ("Cool_P.pak", "cool"));

        var plan = await Lifecycle().PlanAsync(Game(GameProfiles.BlackMythWukong), LifecycleAction.Disable, [id], CancellationToken.None);

        Assert.False(plan.CanApply);
        Assert.Contains(plan.Blockers, b => b.Contains("not been verified", StringComparison.Ordinal));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Lifecycle().ApplyAsync(plan, CancellationToken.None));
        Assert.Equal("cool", Read("Cool_P.pak"));
    }

    [Fact]
    public async Task Cancelled_plan_leaves_no_staging_behind()
    {
        var id = await Install("Cool.zip", ("Cool_P.pak", "cool"));
        await Run(LifecycleAction.Disable, id);

        var plan = await Lifecycle().PlanAsync(Game(), LifecycleAction.Enable, [id], CancellationToken.None);
        Assert.Equal(1, StagingFolders());
        Lifecycle().Discard(plan);

        Assert.Equal(0, StagingFolders());
        Assert.False(Exists("Cool_P.pak"));
    }
}
