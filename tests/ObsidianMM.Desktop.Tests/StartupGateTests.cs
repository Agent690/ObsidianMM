using ObsidianMM.Desktop.Platform;

namespace ObsidianMM.Desktop.Tests;

/// <summary>BUG-029: a second launch hands over to the open window and never runs start-up work itself.</summary>
public class StartupGateTests
{
    private const string Link = "nxm://blackmythwukong/mods/123/files/456?key=abc&expires=4102444800";
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    [Fact]
    public void The_first_copy_owns_the_data_folder_and_sends_nothing()
    {
        var sent = new List<string>();

        var role = StartupGate.Decide(ownsDataFolder: true, Link, m => { sent.Add(m); return true; }, Patience, _ => { });

        Assert.Equal(StartupRole.Owner, role);
        Assert.Empty(sent);
    }

    [Fact]
    public void A_plain_second_launch_asks_the_open_window_to_come_forward()
    {
        var sent = new List<string>();

        var role = StartupGate.Decide(ownsDataFolder: false, nxm: null, m => { sent.Add(m); return true; }, Patience, _ => { });

        Assert.Equal(StartupRole.HandedOff, role);
        Assert.Equal([StartupGate.ActivateMessage], sent);
    }

    [Fact]
    public void A_second_launch_with_a_link_hands_the_link_over()
    {
        var sent = new List<string>();

        var role = StartupGate.Decide(ownsDataFolder: false, Link, m => { sent.Add(m); return true; }, Patience, _ => { });

        Assert.Equal(StartupRole.HandedOff, role);
        Assert.Equal([Link], sent);
    }

    [Fact]
    public void A_second_launch_keeps_trying_while_the_first_window_is_still_starting()
    {
        var attempts = 0;
        var waited = TimeSpan.Zero;

        var role = StartupGate.Decide(ownsDataFolder: false, Link, _ => ++attempts >= 4, Patience, d => waited += d);

        Assert.Equal(StartupRole.HandedOff, role);
        Assert.Equal(4, attempts);
        Assert.True(waited < Patience);
    }

    [Fact]
    public void A_second_launch_gives_up_without_owning_anything_when_nobody_answers()
    {
        var waited = TimeSpan.Zero;

        var role = StartupGate.Decide(ownsDataFolder: false, nxm: null, _ => false, Patience, d => waited += d);

        Assert.Equal(StartupRole.AlreadyRunning, role);
        Assert.True(waited >= Patience);
        Assert.True(waited < Patience + TimeSpan.FromSeconds(1));
    }
}

/// <summary>BUG-029: links that reach the open window before it can show them are kept, not lost.</summary>
public class PendingLinksTests
{
    [Fact]
    public void Links_received_during_startup_are_delivered_once_in_order_when_the_window_is_ready()
    {
        var links = new PendingLinks();
        var delivered = new List<string>();

        links.Receive("nxm://a");
        links.Receive("nxm://b");
        Assert.Empty(delivered);

        links.Ready(delivered.Add);
        links.Ready(delivered.Add);

        Assert.Equal(["nxm://a", "nxm://b"], delivered);
    }

    [Fact]
    public void Links_after_the_window_is_ready_go_straight_through()
    {
        var links = new PendingLinks();
        var delivered = new List<string>();
        links.Ready(delivered.Add);

        links.Receive("nxm://c");

        Assert.Equal(["nxm://c"], delivered);
    }

    [Fact]
    public void A_flood_of_messages_before_startup_is_capped()
    {
        var links = new PendingLinks();
        var delivered = new List<string>();

        for (var i = 0; i < PendingLinks.MaxWaiting + 5; i++)
        {
            links.Receive("nxm://" + i);
        }

        links.Ready(delivered.Add);

        Assert.Equal(PendingLinks.MaxWaiting, delivered.Count);
        Assert.Equal("nxm://0", delivered[0]);
    }
}
