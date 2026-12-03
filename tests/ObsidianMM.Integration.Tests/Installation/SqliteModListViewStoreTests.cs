using ObsidianMM.Core.Installation;
using ObsidianMM.Infrastructure.Installation;
using ObsidianMM.Integration.Tests.Deployment;

namespace ObsidianMM.Integration.Tests.Installation;

/// <summary>The My Mods filter and sort per game, kept in the Settings table between runs.</summary>
public sealed class SqliteModListViewStoreTests : DeploymentFixture
{
    [Fact]
    public void A_view_is_saved_per_game_and_read_back_by_a_new_store()
    {
        var first = new SqliteModListViewStore(Database);
        first.Save(3, new ModListView("Enabled", "Name"));
        first.Save(4, new ModListView("Disabled", "LoadOrder"));

        var second = new SqliteModListViewStore(Database);

        Assert.Equal(new ModListView("Enabled", "Name"), second.Load(3));
        Assert.Equal(new ModListView("Disabled", "LoadOrder"), second.Load(4));
        Assert.Null(second.Load(5));
    }

    [Fact]
    public void Saving_again_replaces_the_view()
    {
        var store = new SqliteModListViewStore(Database);
        store.Save(3, new ModListView("Enabled", "Name"));

        store.Save(3, new ModListView("All", "EnabledFirst"));

        Assert.Equal(new ModListView("All", "EnabledFirst"), store.Load(3));
    }
}
