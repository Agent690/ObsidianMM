using ObsidianMM.Core.Compatibility;

namespace ObsidianMM.Core.Tests;

/// <summary>The compatibility check reports facts per mod; a mod's level is its worst check, and nothing is a score.</summary>
public class CompatibilityModelTests
{
    private static CompatibilityCheck Check(CompatibilityLevel level, string text) => new("id-" + text, CompatibilityArea.GameBuild, level, text);

    [Fact]
    public void A_mod_is_as_bad_as_its_worst_check_and_says_why()
    {
        var mod = new ModCompatibility(1, "Cloak",
            [Check(CompatibilityLevel.Ok, "Files fine."), Check(CompatibilityLevel.Blocked, "Needs UE4SS."), Check(CompatibilityLevel.Warning, "Old build.")]);

        Assert.Equal(CompatibilityLevel.Blocked, mod.Level);
        Assert.Equal("Needs UE4SS.", mod.Summary);
    }

    [Fact]
    public void A_mod_with_no_checks_is_unknown()
    {
        var mod = new ModCompatibility(1, "Cloak", []);

        Assert.Equal(CompatibilityLevel.Unknown, mod.Level);
        Assert.Equal("Not checked yet.", mod.Summary);
    }

    [Fact]
    public void The_report_counts_mods_by_level_and_leaves_out_zeros()
    {
        var report = new CompatibilityReport(DateTimeOffset.UnixEpoch, [],
        [
            new ModCompatibility(1, "A", [Check(CompatibilityLevel.Blocked, "x")]),
            new ModCompatibility(2, "B", [Check(CompatibilityLevel.Warning, "y")]),
            new ModCompatibility(3, "C", [Check(CompatibilityLevel.Warning, "z")]),
            new ModCompatibility(4, "D", [Check(CompatibilityLevel.Ok, "w")]),
        ]);

        Assert.Equal("1 blocked, 2 with warnings, 1 OK.", report.SummaryText);
        Assert.True(report.HasBlocked);
        Assert.Same(report.Mods[1], report.For(2));
        Assert.Null(report.For(99));
    }

    [Fact]
    public void A_system_problem_is_counted_too()
    {
        var report = new CompatibilityReport(DateTimeOffset.UnixEpoch,
            [new CompatibilityCheck("system-windows", CompatibilityArea.System, CompatibilityLevel.Blocked, "Needs 64-bit Windows.")], []);

        Assert.Equal("No mods installed. This PC: 1 blocked.", report.SummaryText);
        Assert.True(report.HasBlocked);
    }

    [Fact]
    public void Unconfirmed_mods_are_named_as_such()
    {
        var report = new CompatibilityReport(DateTimeOffset.UnixEpoch, [],
            [new ModCompatibility(1, "A", [Check(CompatibilityLevel.Unknown, "x")]), new ModCompatibility(2, "B", [Check(CompatibilityLevel.Ok, "y")])]);

        Assert.Equal("1 not confirmed yet, 1 OK.", report.SummaryText);
        Assert.False(report.HasBlocked);
    }
}
