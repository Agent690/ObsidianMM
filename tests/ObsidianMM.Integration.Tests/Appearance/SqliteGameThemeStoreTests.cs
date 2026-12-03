using ObsidianMM.Infrastructure.Settings;
using ObsidianMM.Integration.Tests.Deployment;

namespace ObsidianMM.Integration.Tests.Appearance;

/// <summary>The theme chosen for one game, kept in the Settings table between runs.</summary>
public sealed class SqliteGameThemeStoreTests : DeploymentFixture
{
    [Fact]
    public void A_theme_is_saved_per_game_and_read_back_by_a_new_store()
    {
        var first = new SqliteGameThemeStore(Database);
        first.Save("wukong", "crimson");
        first.Save("stellarblade", "imperial");

        var second = new SqliteGameThemeStore(Database);

        Assert.Equal("crimson", second.Load("wukong"));
        Assert.Equal("imperial", second.Load("stellarblade"));
        Assert.Null(second.Load("other"));
    }

    [Fact]
    public void Saving_no_theme_forgets_the_game_theme()
    {
        var store = new SqliteGameThemeStore(Database);
        store.Save("wukong", "crimson");

        store.Save("wukong", null);

        Assert.Null(new SqliteGameThemeStore(Database).Load("wukong"));
    }
}
