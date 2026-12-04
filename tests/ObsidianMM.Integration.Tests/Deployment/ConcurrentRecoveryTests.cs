using ObsidianMM.Core.Deployment;
using ObsidianMM.Deployment;

namespace ObsidianMM.Integration.Tests.Deployment;

/// <summary>
/// BUG-029: start-up recovery must leave alone a game that another ObsidianMM window is changing right now. It used to
/// mark that window's live change as rolled back (orphan sweep, no lock) or throw and crash start-up (pending journal).
/// </summary>
public sealed class ConcurrentRecoveryTests : DeploymentFixture
{
    private const string A = @"b1\Content\Paks\~mods\ModA_P.pak";

    /// <summary>Holds the per-game lock the way a deploying window does.</summary>
    private FileStream HoldGameLock()
    {
        Directory.CreateDirectory(LocksDirectory);
        var path = Path.Combine(LocksDirectory, Installation.Id.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".lock");
        return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
    }

    [Fact]
    public void Recovery_skips_a_game_another_window_is_changing_and_says_so()
    {
        var crashing = Coordinator(new CrashAt(FaultPoint.AfterIntent, 0));
        var plan = crashing.PlanInstall(Installation, DeployRoot, [Staged(A, "content A")]);
        Assert.Throws<SimulatedCrashException>(() => crashing.Execute(plan));

        RecoveryReport report;
        using (HoldGameLock())
        {
            report = Coordinator().Recover();
        }

        Assert.Equal((0, 0, 0), (report.RolledBack, report.RolledForward, report.Blocked));
        Assert.Contains(report.Problems, p => p.Contains("another ObsidianMM window", StringComparison.Ordinal));
        Assert.Single(Journal.ReadPending());

        // Once the other window lets go, recovery finishes the job as usual.
        var later = Coordinator().Recover();
        Assert.Equal(1, later.RolledBack);
        Assert.Empty(Journal.ReadPending());
    }

    [Fact]
    public void Orphan_sweep_leaves_a_live_change_of_another_window_running()
    {
        // A window has created its database row but not yet its journal, and holds the game's lock.
        var crashing = Coordinator(new CrashAt(FaultPoint.AfterBegin));
        var plan = crashing.PlanInstall(Installation, DeployRoot, [Staged(A, "content A")]);
        Assert.Throws<SimulatedCrashException>(() => crashing.Execute(plan));
        var tx = Assert.Single(Store.GetRunningTransactionIds());
        File.Delete(Journal.PathFor(tx));

        RecoveryReport report;
        using (HoldGameLock())
        {
            report = Coordinator().Recover();
        }

        Assert.Equal(TransactionState.Running, Store.GetState(tx));
        Assert.Equal(0, report.RolledBack);
        Assert.Contains(report.Problems, p => p.Contains("another ObsidianMM window", StringComparison.Ordinal));
    }
}
