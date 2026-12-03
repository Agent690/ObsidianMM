using System.Text.Json;
using ObsidianMM.Core.Deployment;
using ObsidianMM.Deployment;

namespace ObsidianMM.Integration.Tests.Deployment;

/// <summary>
/// S02 (BUG-002, BUG-004): a journal damaged on disk must never let recovery report "undone" while it could not see
/// every step. Damage that hides steps blocks the game for review; a journal that only lost its first line, with
/// nothing after it, is closed safely, because that line is written before any change.
/// </summary>
public sealed class JournalDamageTests : DeploymentFixture
{
    private const string ModA = @"b1\Content\Paks\~mods\ModA_P.pak";
    private const string ModB = @"b1\Content\Paks\~mods\ModB_P.pak";
    private const string ModC = @"b1\Content\Paks\~mods\ModC_P.pak";

    private long CrashedInstall(FaultPoint point, int seq)
    {
        var coordinator = Coordinator(new CrashAt(point, seq));
        var plan = coordinator.PlanInstall(Installation, DeployRoot, [Staged(ModA, "a"), Staged(ModB, "b"), Staged(ModC, "c")]);
        Assert.Throws<SimulatedCrashException>(() => coordinator.Execute(plan));
        return Assert.Single(Store.GetRunningTransactionIds());
    }

    private void Damage(long tx, Func<string[], int> pickLine)
    {
        var path = Journal.PathFor(tx);
        var lines = File.ReadAllText(path).Split('\n', StringSplitOptions.RemoveEmptyEntries);
        lines[pickLine(lines)] = "{\"t\":\"int\u0000\u0000 damaged on disk";
        File.WriteAllText(path, string.Join('\n', lines) + "\n");
    }

    private static string PathOf(string line) => JsonDocument.Parse(line).RootElement.GetProperty("path").GetString()!;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Recovery_finalizes_a_durable_rollback_without_writing_game_files(bool targeted)
    {
        var tx = CrashedInstall(FaultPoint.AfterBegin, -1);
        Journal.Append(tx, new JournalRecord { Type = DeploymentJournal.RolledBack });
        Probe.Running = true;

        var coordinator = Coordinator();
        var report = coordinator.Recover(targeted ? Installation.Id : null);

        Assert.Equal(1, report.RolledBack);
        Assert.False(report.NeedsAttention);
        Assert.Equal(TransactionState.RolledBack, Store.GetState(tx));
        Assert.Empty(Store.GetRunningTransactionIds());
        Assert.False(File.Exists(Journal.PathFor(tx)));
        Assert.False(File.Exists(Full(ModA)));
        Assert.Equal(0, coordinator.Recover().RolledBack);
    }

    [Fact]
    public void Damage_in_the_middle_of_a_journal_blocks_for_review_instead_of_reporting_it_undone()
    {
        var tx = CrashedInstall(FaultPoint.AfterDone, 2); // all three files written, not committed
        var intents = File.ReadAllLines(Journal.PathFor(tx)).Where(l => l.Contains("\"t\":\"intent\"", StringComparison.Ordinal)).ToList();
        var hidden = PathOf(intents[1]);
        Damage(tx, lines => Array.IndexOf(lines, intents[1]));

        var report = Coordinator().Recover();

        Assert.Equal(1, report.Blocked);
        Assert.Equal(TransactionState.RecoveryBlocked, Store.GetState(tx));
        Assert.Contains(report.Problems, p => p.Contains("damaged", StringComparison.OrdinalIgnoreCase));
        Assert.False(File.Exists(Full(PathOf(intents[0])))); // readable steps are still undone,
        Assert.False(File.Exists(Full(PathOf(intents[2])))); // including those after the damage
        Assert.True(File.Exists(Full(hidden)));              // the hidden one is left for review, not guessed at
    }

    [Fact]
    public void A_journal_whose_only_line_is_damaged_is_closed_as_undone()
    {
        var tx = CrashedInstall(FaultPoint.AfterBegin, -1); // only "begin" was written; no file changed
        Damage(tx, _ => 0);

        var report = Coordinator().Recover();

        Assert.Equal(1, report.RolledBack);
        Assert.Equal(TransactionState.RolledBack, Store.GetState(tx));
        Assert.False(File.Exists(Journal.PathFor(tx))); // moved out of the pending folder
        Assert.False(File.Exists(Full(ModA)));
    }

    [Fact]
    public void A_journal_whose_begin_is_damaged_but_has_later_steps_blocks_for_review()
    {
        var tx = CrashedInstall(FaultPoint.AfterDone, 0); // the first file was written
        Damage(tx, _ => 0);

        var report = Coordinator().Recover();

        Assert.Equal(1, report.Blocked);
        Assert.Equal(TransactionState.RecoveryBlocked, Store.GetState(tx));
        Assert.Contains(report.Problems, p => p.Contains("journal", StringComparison.OrdinalIgnoreCase));
        Assert.Throws<DeploymentRefusedException>(() =>
            Coordinator().PlanInstall(Installation, DeployRoot, [Staged(@"b1\Content\Paks\~mods\Other_P.pak", "x")])); // the game is locked
    }
}
