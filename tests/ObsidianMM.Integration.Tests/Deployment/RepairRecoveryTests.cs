using ObsidianMM.Core.Deployment;
using ObsidianMM.Deployment;

namespace ObsidianMM.Integration.Tests.Deployment;

/// <summary>
/// Repair (Restore steps) under failure injection: a crash at every point of a repair either leaves the folder exactly
/// as it was before the repair (changed copy or missing file) or, after the database commit, as repaired.
/// The changed copy is never lost.
/// </summary>
public sealed class RepairRecoveryTests : DeploymentFixture
{
    private const string Target = DeployRoot + @"\Repair_P.pak";

    private DeploymentFile Installed()
    {
        var file = Staged(Target, "installed content");
        var coordinator = Coordinator();
        coordinator.Execute(coordinator.PlanInstall(Installation, DeployRoot, [file]));
        return file;
    }

    [Fact]
    public void Repair_puts_a_missing_file_back_without_changing_ownership()
    {
        var file = Installed();
        File.Delete(Full(Target));
        var coordinator = Coordinator();

        var plan = coordinator.PlanRepair(Installation, DeployRoot, [file]);
        var step = Assert.Single(plan.Steps);
        Assert.Equal(StepAction.Restore, step.Action);
        Assert.Null(step.ExpectedSha256);
        coordinator.Execute(plan);

        Assert.Equal("installed content", File.ReadAllText(Full(Target)));
        Assert.Equal(1, OwnerRows());
    }

    [Fact]
    public void Repair_backs_up_a_changed_file_before_replacing_it()
    {
        var file = Installed();
        File.WriteAllText(Full(Target), "edited by hand");
        var coordinator = Coordinator();

        var plan = coordinator.PlanRepair(Installation, DeployRoot, [file]);
        var result = coordinator.Execute(plan);

        Assert.Equal("installed content", File.ReadAllText(Full(Target)));
        var backups = Directory.GetFiles(Paths.BackupsDirectory, "*.bak", SearchOption.AllDirectories);
        Assert.Contains(backups, b => File.ReadAllText(b) == "edited by hand");
        Assert.Contains(backups, b => b.Contains($"tx-{result.TransactionId:D10}", StringComparison.Ordinal));
    }

    [Fact]
    public void Repair_of_an_intact_file_plans_nothing()
    {
        var file = Installed();

        Assert.Empty(Coordinator().PlanRepair(Installation, DeployRoot, [file]).Steps);
    }

    [Fact]
    public void Repair_refuses_files_ObsidianMM_does_not_own()
    {
        var foreign = Staged(DeployRoot + @"\UserOwn_P.pak", "replacement");

        var ex = Assert.Throws<DeploymentRefusedException>(() => Coordinator().PlanRepair(Installation, DeployRoot, [foreign]));

        Assert.Equal(RefusalReason.NotOwned, ex.Reason);
        Assert.Equal("installed by hand, not by ObsidianMM", File.ReadAllText(Full(DeployRoot + @"\UserOwn_P.pak")));
    }

    [Fact]
    public void Repair_plan_goes_stale_if_the_file_changes_again_after_preview()
    {
        var file = Installed();
        File.WriteAllText(Full(Target), "edited by hand");
        var coordinator = Coordinator();
        var plan = coordinator.PlanRepair(Installation, DeployRoot, [file]);

        File.WriteAllText(Full(Target), "edited again");

        var ex = Assert.Throws<DeploymentRefusedException>(() => coordinator.Execute(plan));
        Assert.Equal(RefusalReason.StalePlan, ex.Reason);
        Assert.Equal("edited again", File.ReadAllText(Full(Target)));
    }

    public static TheoryData<FaultPoint, bool> CrashPoints()
    {
        var data = new TheoryData<FaultPoint, bool>();
        foreach (var changed in new[] { true, false })
        {
            foreach (var point in new[]
            {
                FaultPoint.AfterBegin, FaultPoint.AfterBackup, FaultPoint.AfterIntent, FaultPoint.AfterTempWrite, FaultPoint.AfterMove,
                FaultPoint.AfterDone, FaultPoint.BeforeDatabaseCommit, FaultPoint.AfterDatabaseCommit,
            })
            {
                if (point == FaultPoint.AfterBackup && !changed)
                {
                    continue; // Nothing to back up when the file is missing.
                }

                data.Add(point, changed);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(CrashPoints))]
    public void Crash_during_repair_recovers_to_before_or_after(FaultPoint point, bool changed)
    {
        var file = Installed();
        if (changed)
        {
            File.WriteAllText(Full(Target), "edited by hand");
        }
        else
        {
            File.Delete(Full(Target));
        }

        var before = Snapshot();
        var plan = Coordinator().PlanRepair(Installation, DeployRoot, [file]);

        Assert.Throws<SimulatedCrashException>(() => Coordinator(new CrashAt(point)).Execute(plan));
        var report = Coordinator().Recover();

        Assert.False(report.NeedsAttention, string.Join(" | ", report.Problems));
        if (point == FaultPoint.AfterDatabaseCommit)
        {
            Assert.Equal(1, report.RolledForward);
            Assert.Equal("installed content", File.ReadAllText(Full(Target)));
        }
        else
        {
            AssertSameFolder(before, Snapshot());
        }

        Assert.Equal(1, OwnerRows());
        Assert.Empty(Coordinator().Recover().Problems);
    }
}
