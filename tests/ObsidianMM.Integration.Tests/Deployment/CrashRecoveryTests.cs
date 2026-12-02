using ObsidianMM.Core.Deployment;
using ObsidianMM.Deployment;

namespace ObsidianMM.Integration.Tests.Deployment;

/// <summary>
/// TEST_PLAN.md: inject a failure before and after each journal, filesystem and database transition, restart
/// (a fresh coordinator), recover, and verify the game folder is exactly as before, exactly as intended, or blocked
/// for review. Recovery is then run again to prove it is idempotent.
/// </summary>
public sealed class CrashRecoveryTests : DeploymentFixture
{
    private const string A = @"b1\Content\Paks\~mods\ModA_P.pak";
    private const string B = @"b1\Content\Paks\~mods\Sub\ModB_P.pak";
    private const string C = @"b1\Content\Paks\~mods\ModC_P.utoc";

    public static TheoryData<FaultPoint, int> InstallCrashes()
    {
        var data = new TheoryData<FaultPoint, int> { { FaultPoint.AfterBegin, -1 } };
        foreach (var point in new[] { FaultPoint.AfterIntent, FaultPoint.AfterTempWrite, FaultPoint.AfterMove, FaultPoint.AfterDone })
        {
            for (var seq = 0; seq < 3; seq++)
            {
                data.Add(point, seq);
            }
        }

        data.Add(FaultPoint.BeforeDatabaseCommit, -1);
        data.Add(FaultPoint.AfterDatabaseCommit, -1);
        return data;
    }

    public static TheoryData<FaultPoint, int> UninstallCrashes()
    {
        var data = new TheoryData<FaultPoint, int> { { FaultPoint.AfterBegin, -1 } };
        foreach (var point in new[] { FaultPoint.AfterBackup, FaultPoint.AfterIntent, FaultPoint.AfterMove, FaultPoint.AfterDone })
        {
            for (var seq = 0; seq < 3; seq++)
            {
                data.Add(point, seq);
            }
        }

        data.Add(FaultPoint.BeforeDatabaseCommit, -1);
        data.Add(FaultPoint.AfterDatabaseCommit, -1);
        return data;
    }

    private static void AssertNothingToRecover(RecoveryReport second) =>
        Assert.Equal((0, 0, 0), (second.RolledBack, second.RolledForward, second.Blocked));

    private DeploymentFile[] Files() => [Staged(A, "content A"), Staged(B, "content B"), Staged(C, "content C")];

    [Theory]
    [MemberData(nameof(InstallCrashes))]
    public void Install_crash_at_any_point_recovers_to_before_or_after(FaultPoint point, int seq)
    {
        var files = Files();
        var before = Snapshot();
        var crashing = Coordinator(new CrashAt(point, seq));
        var plan = crashing.PlanInstall(Installation, DeployRoot, files);

        Assert.Throws<SimulatedCrashException>(() => crashing.Execute(plan));

        // "Restart": a new coordinator with no memory of the crashed one.
        var report = Coordinator().Recover();

        Assert.Equal(0, report.Blocked);
        if (point == FaultPoint.AfterDatabaseCommit)
        {
            Assert.Equal(1, report.RolledForward);
            Assert.All(files, f => Assert.Equal(File.ReadAllText(f.SourcePath), File.ReadAllText(Full(f.RelativePath))));
            Assert.Equal(3, OwnerRows());
        }
        else
        {
            Assert.Equal(1, report.RolledBack);
            AssertSameFolder(before, Snapshot());
            Assert.Equal(0, OwnerRows());
        }

        Assert.Empty(Journal.ReadPending());
        AssertNothingToRecover(Coordinator().Recover());

        // The installation is usable again.
        Assert.False(Store.HasBlockedTransactions(Installation.Id));
    }

    [Theory]
    [MemberData(nameof(UninstallCrashes))]
    public void Uninstall_crash_at_any_point_recovers_to_installed_or_removed(FaultPoint point, int seq)
    {
        var files = Files();
        Coordinator().Execute(Coordinator().PlanInstall(Installation, DeployRoot, files));
        var installed = Snapshot();

        var crashing = Coordinator(new CrashAt(point, seq));
        var plan = crashing.PlanUninstall(Installation, DeployRoot, files.Select(f => f.ModFileId).ToList());
        Assert.Throws<SimulatedCrashException>(() => crashing.Execute(plan));

        var report = Coordinator().Recover();

        Assert.Equal(0, report.Blocked);
        if (point == FaultPoint.AfterDatabaseCommit)
        {
            Assert.Equal(1, report.RolledForward);
            Assert.All(files, f => Assert.False(File.Exists(Full(f.RelativePath))));
            Assert.Equal(0, OwnerRows());
        }
        else
        {
            Assert.Equal(1, report.RolledBack);
            AssertSameFolder(installed, Snapshot());
            Assert.Equal(3, OwnerRows());
        }

        Assert.Empty(Journal.ReadPending());
        AssertNothingToRecover(Coordinator().Recover());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Crash_during_recovery_is_recovered_on_the_next_start(int recoverySeq)
    {
        var before = Snapshot();
        var crashing = Coordinator(new CrashAt(FaultPoint.AfterMove, 2));
        Assert.Throws<SimulatedCrashException>(() => crashing.Execute(crashing.PlanInstall(Installation, DeployRoot, Files())));

        Assert.Throws<SimulatedCrashException>(() => Coordinator(new CrashAt(FaultPoint.DuringRecovery, recoverySeq)).Recover());
        var report = Coordinator().Recover();

        Assert.Equal(1, report.RolledBack);
        AssertSameFolder(before, Snapshot());
    }

    [Fact]
    public void Repeated_crashes_on_restart_still_converge()
    {
        var before = Snapshot();
        var crashing = Coordinator(new CrashAt(FaultPoint.AfterDone, 1));
        Assert.Throws<SimulatedCrashException>(() => crashing.Execute(crashing.PlanInstall(Installation, DeployRoot, Files())));

        for (var attempt = 0; attempt < 3; attempt++)
        {
            Assert.Throws<SimulatedCrashException>(() => Coordinator(new CrashAt(FaultPoint.DuringRecovery)).Recover());
        }

        Coordinator().Recover();
        AssertSameFolder(before, Snapshot());
    }

    [Fact]
    public void File_changed_by_someone_else_after_a_crash_blocks_instead_of_guessing()
    {
        var crashing = Coordinator(new CrashAt(FaultPoint.AfterMove, 0));
        var plan = crashing.PlanInstall(Installation, DeployRoot, Files());
        Assert.Throws<SimulatedCrashException>(() => crashing.Execute(plan));
        File.WriteAllText(Full(A), "the user replaced it before restarting");

        var report = Coordinator().Recover();

        Assert.Equal(1, report.Blocked);
        Assert.NotEmpty(report.Problems);
        Assert.Equal("the user replaced it before restarting", File.ReadAllText(Full(A)));
        Assert.True(Store.HasBlockedTransactions(Installation.Id));

        // Emergency lockdown: no further changes to this installation until reviewed.
        var ex = Assert.Throws<DeploymentRefusedException>(() =>
            Coordinator().PlanInstall(Installation, DeployRoot, [Staged(@"b1\Content\Paks\~mods\Other_P.pak", "x")]));
        Assert.Equal(RefusalReason.RecoveryPending, ex.Reason);
    }

    [Fact]
    public void Missing_backup_blocks_instead_of_losing_the_file_silently()
    {
        var files = Files();
        Coordinator().Execute(Coordinator().PlanInstall(Installation, DeployRoot, files));
        var crashing = Coordinator(new CrashAt(FaultPoint.AfterMove, 0));
        Assert.Throws<SimulatedCrashException>(() =>
            crashing.Execute(crashing.PlanUninstall(Installation, DeployRoot, files.Select(f => f.ModFileId).ToList())));

        foreach (var backup in Directory.GetFiles(Paths.BackupsDirectory, "*.bak", SearchOption.AllDirectories))
        {
            File.Delete(backup);
        }

        var report = Coordinator().Recover();

        Assert.Equal(1, report.Blocked);
        Assert.Contains(report.Problems, p => p.Contains("backup", StringComparison.Ordinal));
        Assert.True(Store.HasBlockedTransactions(Installation.Id));
    }

    [Fact]
    public void Leftover_temp_file_from_a_crash_is_removed_only_when_it_is_ours()
    {
        var before = Snapshot();
        var crashing = Coordinator(new CrashAt(FaultPoint.AfterTempWrite, 0));
        Assert.Throws<SimulatedCrashException>(() => crashing.Execute(crashing.PlanInstall(Installation, DeployRoot, Files())));
        Assert.Contains(Snapshot().Keys, k => k.EndsWith(".tmp", StringComparison.Ordinal));

        var unrelatedTemp = Full(@"b1\Content\Paks\~mods\someone-elses.tmp");
        File.WriteAllText(unrelatedTemp, "not ours");

        Coordinator().Recover();

        Assert.True(File.Exists(unrelatedTemp));
        File.Delete(unrelatedTemp);
        AssertSameFolder(before, Snapshot());
    }
    // ───────────── CQA-03: a temporary file is journaled before it is written ─────────────

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void A_crash_between_the_temporary_copy_and_its_journal_record_leaves_no_hidden_file(int seq)
    {
        // Before CQA-03 the copy came first and its name was journaled after it, so a crash in between left a hidden
        // .omm-<id>.tmp in the mods folder that recovery did not know about.
        var before = Snapshot();
        var crashing = Coordinator(new CrashAt(FaultPoint.AfterTempCopy, seq));
        Assert.Throws<SimulatedCrashException>(() => crashing.Execute(crashing.PlanInstall(Installation, DeployRoot, Files())));

        var report = Coordinator().Recover();

        Assert.Equal((1, 0), (report.RolledBack, report.Blocked));
        AssertSameFolder(before, Snapshot());
        Assert.Empty(Journal.ReadPending());
        AssertNothingToRecover(Coordinator().Recover());
    }

    [Fact]
    public void A_partly_written_temporary_file_is_removed_by_recovery()
    {
        // A crash during the copy leaves a partial file whose content matches nothing; its journaled name proves it is ours.
        var before = Snapshot();
        var crashing = Coordinator(new CrashAt(FaultPoint.AfterTempPlanned, 0));
        Assert.Throws<SimulatedCrashException>(() => crashing.Execute(crashing.PlanInstall(Installation, DeployRoot, Files())));
        var planned = Assert.Single(Assert.Single(Journal.ReadPending()).PlannedTemporaryFiles[0]);
        var partial = Full($@"b1\Content\Paks\~mods\.omm-{planned:N}.tmp");
        File.WriteAllText(partial, "half a fi");

        var report = Coordinator().Recover();

        Assert.Equal((1, 0), (report.RolledBack, report.Blocked));
        Assert.False(File.Exists(partial));
        AssertSameFolder(before, Snapshot());
    }

    [Fact]
    public void A_temporary_file_the_journal_does_not_name_is_left_alone()
    {
        // Ownership: only names this transaction journaled are removed, even when they look like ours.
        var crashing = Coordinator(new CrashAt(FaultPoint.AfterTempCopy, 0));
        Assert.Throws<SimulatedCrashException>(() => crashing.Execute(crashing.PlanInstall(Installation, DeployRoot, Files())));
        var lookalike = Full($@"b1\Content\Paks\~mods\.omm-{Guid.NewGuid():N}.tmp");
        File.WriteAllText(lookalike, "not named in the journal");

        Coordinator().Recover();

        Assert.True(File.Exists(lookalike));
        Assert.Single(Snapshot().Keys, k => k.EndsWith(".tmp", StringComparison.Ordinal));
    }

    [Fact]
    public void A_crash_while_recovery_restores_a_backup_leaves_no_hidden_file()
    {
        // Recovery's own restore wrote an unjournaled temporary file too.
        var files = Files();
        Coordinator().Execute(Coordinator().PlanInstall(Installation, DeployRoot, files));
        var installed = Snapshot();
        var crashing = Coordinator(new CrashAt(FaultPoint.AfterMove, 0));
        Assert.Throws<SimulatedCrashException>(() => crashing.Execute(crashing.PlanUninstall(Installation, DeployRoot, files.Select(f => f.ModFileId).ToList())));

        Assert.Throws<SimulatedCrashException>(() => Coordinator(new CrashAt(FaultPoint.AfterTempCopy, 0)).Recover());
        var report = Coordinator().Recover();

        Assert.Equal((1, 0), (report.RolledBack, report.Blocked));
        AssertSameFolder(installed, Snapshot());
        AssertNothingToRecover(Coordinator().Recover());
    }

    [Fact]
    public void An_io_failure_after_the_database_commit_keeps_the_installed_files_and_owners()
    {
        var coordinator = Coordinator(new FailAfterCommit());
        var file = Files().First();
        var result = coordinator.Execute(coordinator.PlanInstall(Installation, DeployRoot, [file]));

        Assert.Equal(TransactionState.Committed, Store.GetState(result.TransactionId));
        Assert.Single(Store.GetOwners(Installation.Id, file.RelativePath));
        Assert.True(File.Exists(Full(file.RelativePath)));
        Assert.Equal(1, Coordinator().Recover().RolledForward);
        Assert.Single(Store.GetOwners(Installation.Id, file.RelativePath));
        Assert.True(File.Exists(Full(file.RelativePath)));
    }

    [Fact]
    public void Startup_defers_rollback_until_the_game_is_closed()
    {
        var coordinator = Coordinator(new CrashAt(FaultPoint.AfterMove, 0));
        var file = Files().First();
        Assert.Throws<SimulatedCrashException>(() =>
            coordinator.Execute(coordinator.PlanInstall(Installation, DeployRoot, [file])));
        Probe.Running = true;

        Assert.Equal(1, Coordinator().Recover().Blocked);
        Assert.True(File.Exists(Full(file.RelativePath)));
        Assert.True(Store.HasBlockedTransactions(Installation.Id));

        Probe.Running = false;
        Assert.Equal(1, Coordinator().Recover().RolledBack);
        Assert.False(File.Exists(Full(file.RelativePath)));
        Assert.False(Store.HasBlockedTransactions(Installation.Id));
    }

    private sealed class FailAfterCommit : IFaultInjector
    {
        public void Hit(FaultPoint point, int seq)
        {
            if (point == FaultPoint.AfterDatabaseCommit)
            {
                throw new IOException("Journal finalization failed.");
            }
        }
    }

}
