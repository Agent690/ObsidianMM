using ObsidianMM.Core.Deployment;
using ObsidianMM.Deployment;

namespace ObsidianMM.Integration.Tests.Deployment;

/// <summary>
/// BUG-033: transaction numbers come from the database (INTEGER PRIMARY KEY, no AUTOINCREMENT). After the database is
/// restored from a migration backup, numbers are handed out again while backup folders and journals from before the
/// restore are still on disk under the same numbers.
/// </summary>
public sealed class ReusedTransactionNumberTests : DeploymentFixture
{
    private const string A = @"b1\Content\Paks\~mods\ModA_P.pak";

    /// <summary>The number the next transaction will get, as SQLite assigns it.</summary>
    private long NextTransactionNumber()
    {
        using var connection = Database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COALESCE(MAX(id), 0) + 1 FROM Transactions;";
        return (long)command.ExecuteScalar()!;
    }

    private void Sql(string sql)
    {
        using var connection = Database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    [Fact]
    public void An_old_backup_folder_with_the_same_number_does_not_break_an_uninstall()
    {
        var files = new[] { Staged(A, "content A") };
        Coordinator().Execute(Coordinator().PlanInstall(Installation, DeployRoot, files));

        // Backups left by a change that had this number before the database was restored.
        var old = Path.Combine(Paths.BackupsDirectory, $"tx-{NextTransactionNumber():D10}");
        Directory.CreateDirectory(old);
        for (var seq = 0; seq < 10; seq++)
        {
            File.WriteAllText(Path.Combine(old, $"{seq:D5}.bak"), "backup from before the restore");
        }

        Coordinator().Execute(Coordinator().PlanUninstall(Installation, DeployRoot, files.Select(f => f.ModFileId).ToList()));

        Assert.False(File.Exists(Full(A)));
        Assert.All(Directory.GetFiles(old), f => Assert.Equal("backup from before the restore", File.ReadAllText(f)));
    }

    [Fact]
    public void A_finished_journal_never_replaces_an_earlier_one_with_the_same_number()
    {
        var number = NextTransactionNumber();
        Directory.CreateDirectory(Journal.CompletedDirectory);
        var earlier = Path.Combine(Journal.CompletedDirectory, Path.GetFileName(Journal.PathFor(number)));
        File.WriteAllText(earlier, "journal from before the restore");

        Coordinator().Execute(Coordinator().PlanInstall(Installation, DeployRoot, [Staged(A, "content A")]));

        Assert.Equal("journal from before the restore", File.ReadAllText(earlier));
        Assert.Equal(2, Directory.GetFiles(Journal.CompletedDirectory).Length);
    }

    [Fact]
    public void Recovery_does_not_take_the_database_word_for_a_different_change_with_the_same_number()
    {
        // An install is interrupted just before its database commit: its journal is pending and ModA_P.pak is in the game.
        var crashing = Coordinator(new CrashAt(FaultPoint.BeforeDatabaseCommit));
        var plan = crashing.PlanInstall(Installation, DeployRoot, [Staged(A, "content A")]);
        var number = NextTransactionNumber();
        Assert.Throws<SimulatedCrashException>(() => crashing.Execute(plan));

        // The database is restored, and the same number now belongs to a different change that did commit.
        Sql($"UPDATE Transactions SET plan_hash = 'a-different-change', state = 'committed' WHERE id = {number};");

        var report = Coordinator().Recover();

        // The interrupted install is undone, not "rolled forward" on the strength of someone else's commit,
        // and the other change's database record is left as it is.
        Assert.Equal(1, report.RolledBack);
        Assert.Equal(0, report.RolledForward);
        Assert.False(File.Exists(Full(A)));
        Assert.Equal(TransactionState.Committed, Store.GetState(number));
        Assert.Empty(Journal.ReadPending());
    }
}
