using ObsidianMM.Core.Installation;

namespace ObsidianMM.Core.Tests;

public class InstalledModSearchTests
{
    private static InstalledMod Mod(string name, string file = "mod.zip", string? version = null) =>
        new(1, 1, name, new string('a', 64), file, true, 1) { VersionLabel = version };

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void An_empty_query_matches_every_mod(string? query) =>
        Assert.True(InstalledModSearch.Matches(Mod("Better Armor"), query));

    [Theory]
    [InlineData("armor")]
    [InlineData("ARMOR")]
    [InlineData("  better   armor ")]
    [InlineData("arm bett")]
    public void Every_word_must_appear_in_the_name_ignoring_case_and_order(string query) =>
        Assert.True(InstalledModSearch.Matches(Mod("Better Armor"), query));

    [Theory]
    [InlineData("cloak")]
    [InlineData("armor cloak")]
    public void A_word_that_appears_nowhere_does_not_match(string query) =>
        Assert.False(InstalledModSearch.Matches(Mod("Better Armor", "BetterArmor-12-1-0.zip", "1.0"), query));

    [Fact]
    public void The_version_label_and_archive_file_name_are_searched_too()
    {
        var mod = Mod("Better Armor", "BetterArmor-Nexus-1234.zip", "2.1.0");

        Assert.True(InstalledModSearch.Matches(mod, "2.1"));
        Assert.True(InstalledModSearch.Matches(mod, "nexus-1234"));
        Assert.True(InstalledModSearch.Matches(mod, "armor 2.1.0 nexus"));
    }
}
