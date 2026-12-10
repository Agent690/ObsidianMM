using ObsidianMM.Core.Installation;

namespace ObsidianMM.Core.Tests;

/// <summary>
/// BUG-045: a mod's name came straight from the archive's file name, so Nexus downloads showed their mod id, the version
/// again, an upload timestamp and a random suffix ("Wukong Gun Mod 0.11.1 1586 0.11.1 2026-12-01T16-09Z DjwWjVVWX").
/// </summary>
public class ModNamesTests
{
    [Theory]
    // The newer Nexus pattern seen on the owner's PC (build 14): name, mod id, version, ISO timestamp, random suffix.
    [InlineData("Wukong_Gun_Mod_0.11.1_1586_0.11.1_2026-12-01T16-09Z_DjwWjVVWX.zip", "Wukong Gun Mod 0.11.1")]
    [InlineData("B1CSharpLoader_1047_1.2.0_2026-11-30T08-41Z_KVXiVCCof.7z", "B1CSharpLoader 1.2.0")]
    // The classic Nexus pattern: name-modid-version-unixtime.
    [InlineData("Wukong Gun Mod-1586-0-11-1-1733068143.zip", "Wukong Gun Mod 0.11.1")]
    [InlineData("BMWGodToggle-912-1-0-1729000000.zip", "BMWGodToggle 1.0")]
    [InlineData("Better HUD v2-77-2-0-1-1729000000.rar", "Better HUD v2 2.0.1")]
    // Anything else is left as it was (underscores still read as spaces).
    [InlineData("Cool_P.zip", "Cool P")]
    [InlineData("BMWGodToggle.zip", "BMWGodToggle")]
    [InlineData("Mod 2024 Edition.zip", "Mod 2024 Edition")]
    [InlineData("Texture Pack 4K-2.zip", "Texture Pack 4K-2")]
    [InlineData("UE4SS_v3.0.1.zip", "UE4SS v3.0.1")]
    [InlineData(".zip", "Unnamed mod")]
    public void Names_from_archives_drop_nexus_ids_timestamps_and_suffixes(string fileName, string expected) =>
        Assert.Equal(expected, ModNames.FromArchive(fileName));

    [Theory]
    // Names already stored by an earlier build are tidied when shown, without changing what is stored.
    [InlineData("Wukong Gun Mod 0.11.1 1586 0.11.1 2026-12-01T16-09Z DjwWjVVWX", "Wukong Gun Mod 0.11.1")]
    [InlineData("Wukong Gun Mod-1586-0-11-1-1733068143", "Wukong Gun Mod 0.11.1")]
    [InlineData("Cool P", "Cool P")]
    public void Stored_names_are_tidied_the_same_way(string stored, string expected) =>
        Assert.Equal(expected, ModNames.Tidy(stored));

    [Fact]
    public void Very_long_names_are_cut_to_120_characters() =>
        Assert.Equal(120, ModNames.FromArchive(new string('a', 300) + ".zip").Length);
}
