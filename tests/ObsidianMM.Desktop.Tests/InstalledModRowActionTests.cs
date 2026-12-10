using ObsidianMM.Core.Compatibility;
using ObsidianMM.Core.Installation;
using ObsidianMM.Core.Updates;
using ObsidianMM.Desktop.ViewModels;

namespace ObsidianMM.Desktop.Tests;

/// <summary>Design V2 My Mods rows: an on/off switch, the status in words, at most one action that fits, and a ⋯ menu.</summary>
public class InstalledModRowActionTests
{
    private static InstalledMod Mod(bool enabled = true) => new(7, 7, "Cool", new string('a', 64), "Cool.zip", enabled, 1);

    private static readonly LinkedVersion Linked = new(1, 7, "Cool", true, false, "1.0", new ProviderFileRef(ProviderFileRef.Nexus, "blackmythwukong", 1, 2));

    private static InstalledModRow Row(InstalledRowInfo? info = null, bool enabled = true) =>
        new(Mod(enabled), (_, _) => Task.CompletedTask, info);

    private static ModCompatibility Compatibility(CompatibilityLevel level) =>
        new(7, "Cool", [new CompatibilityCheck("x", default, level, "Needs UE4SS.", "Install UE4SS first.")]);

    [Theory]
    [InlineData(true, "Turn off Cool")]
    [InlineData(false, "Turn on Cool")]
    public void The_switch_says_what_it_will_do(bool enabled, string name) =>
        Assert.Equal(name, Row(enabled: enabled).SwitchName);

    [Fact]
    public void A_mod_with_nothing_to_do_has_no_row_action()
    {
        var row = Row();

        Assert.False(row.HasRowAction);
        Assert.Equal(string.Empty, row.RowActionText);
    }

    [Fact]
    public void A_version_that_can_be_switched_to_offers_the_switch()
    {
        var row = Row(new InstalledRowInfo(null, false, null, SwitchFromVersionId: 3, null));

        Assert.Equal("Switch to this version", row.RowActionText);
        Assert.Same(row.SwitchCommand, row.RowActionCommand);
    }

    [Fact]
    public void An_available_update_is_offered_when_there_is_no_switch()
    {
        var update = new UpdateCheckResult(Linked, UpdateStatus.UpdateAvailable, "Version 1.1 is available.");
        var row = Row(new InstalledRowInfo(null, false, update, null, Linked));

        Assert.Equal("Get update", row.RowActionText);
        Assert.Same(row.GetUpdateCommand, row.RowActionCommand);
    }

    [Theory]
    [InlineData(CompatibilityLevel.Warning)]
    [InlineData(CompatibilityLevel.Blocked)]
    public void A_compatibility_problem_offers_why_which_opens_the_details(CompatibilityLevel level)
    {
        var row = Row(new InstalledRowInfo(null, false, null, null, null, Compatibility(level)));

        Assert.Equal("Why?", row.RowActionText);
        Assert.Same(row.ShowDetailsCommand, row.RowActionCommand);
        Assert.Equal("Why? Cool", row.RowActionName);
    }

    [Fact]
    public void A_passing_compatibility_check_needs_no_row_action() =>
        Assert.False(Row(new InstalledRowInfo(null, false, null, null, null, Compatibility(CompatibilityLevel.Ok))).HasRowAction);

    [Fact]
    public void The_details_cover_tile_shows_the_mods_initials() =>
        Assert.Equal("C", Row().Initials);

    [Fact]
    public void The_more_button_names_the_mod() =>
        Assert.Equal("More actions for Cool", Row().MoreActionsName);
}
