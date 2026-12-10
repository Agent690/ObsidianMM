using ObsidianMM.Desktop.ViewModels;

namespace ObsidianMM.Desktop.Tests;

/// <summary>The cover tile shows the game's initials, because no game art ships (Original Glass kit, combined rules).</summary>
public class GameInitialsTests
{
    [Theory]
    [InlineData("Black Myth: Wukong", "BW")]
    [InlineData("Stellar Blade", "SB")]
    [InlineData("Wukong", "W")]
    [InlineData("", "")]
    [InlineData("  -  ", "")]
    public void Initials_are_the_first_letters_of_the_first_and_last_words(string name, string initials) =>
        Assert.Equal(initials, GameInitials.Of(name));
}
