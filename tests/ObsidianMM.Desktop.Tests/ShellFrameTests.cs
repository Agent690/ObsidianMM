using ObsidianMM.Application.Mods;
using ObsidianMM.Core.Games;
using ObsidianMM.Core.Installation;
using ObsidianMM.Desktop.Navigation;
using ObsidianMM.Desktop.ViewModels;
using ObsidianMM.Games;
using ObsidianMM.Games.Classification;
using static ObsidianMM.Desktop.Tests.ProfilesViewModelTests;

namespace ObsidianMM.Desktop.Tests;

/// <summary>
/// Obsidian Glass V2, U02: the shell frame. The sidebar collapses to icons below 1100 units of room, the Profile
/// drop-down switches through the usual preview on My Mods, and the status bar shows real values only.
/// </summary>
public class ShellFrameTests
{
    private static readonly KnownInstallation Game = new(5, GameProfiles.BlackMythWukong.AdapterId, @"C:\Games\Fixture", DetectionSource.Manual, "b1");

    private sealed record Setup(ShellViewModel Shell, ProfilesViewModel Profiles, MyModsViewModel MyMods);

    private static Setup CreateWithProfiles()
    {
        var active = new TestActiveGame(Game);
        var installed = new[]
        {
            new InstalledMod(1, 1, "Alpha", new string('a', 64), "Alpha.zip", true, 1),
            new InstalledMod(2, 2, "Beta", new string('b', 64), "Beta.zip", false, 1),
        };
        var lifecycle = new LifecycleFlowTests.FakeLifecycle(installed);
        var myMods = new MyModsViewModel(new FakeStager(), new FakeFilePicker(), new ArchiveClassificationQuery(new UnrealPackageClassifier(), GameProfiles.All), active, null, null, null, lifecycle);
        var profiles = new ProfilesViewModel(active, new FakeProfiles(), new FakeRelations(), new FakeTransfer(), lifecycle, new FakeMods(installed), myMods,
            new FakeFilePicker(), new FakeSavePicker(null));
        var shell = new ShellViewModel(new TaskCenterViewModel(), new AppearanceViewModel(new FakeSettingsStore(), new FakeThemeApplier()),
            TestShell.CreateGames(), myMods, profiles: profiles);
        return new Setup(shell, profiles, myMods);
    }

    [Fact]
    public void The_sidebar_collapses_to_icons_below_1100_units_of_room()
    {
        var shell = TestShell.Create();
        shell.Appearance.UiScale = 100;
        var changed = new List<string?>();
        shell.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        shell.UpdateWindowWidth(1600);
        Assert.False(shell.IsSidebarCollapsed);

        shell.UpdateWindowWidth(1000);
        Assert.True(shell.IsSidebarCollapsed);
        Assert.Contains(nameof(ShellViewModel.IsSidebarCollapsed), changed);

        // 1300 / 1.25 = 1040 units of room once the interface size is applied.
        shell.UpdateWindowWidth(1300);
        Assert.False(shell.IsSidebarCollapsed);
        shell.Appearance.UiScale = 125;
        Assert.True(shell.IsSidebarCollapsed);
    }

    [Fact]
    public void Without_a_game_the_status_bar_says_so_and_invents_nothing()
    {
        var shell = TestShell.Create();

        Assert.Equal("Ready", shell.StatusReadyText);
        Assert.Equal("No game selected", shell.StatusGameText);
        Assert.Equal("No profile", shell.StatusProfileText);
        Assert.Equal("No mods installed", shell.StatusModsText);
        Assert.Equal("No tasks running", shell.StatusTasksText);
        Assert.Equal("No downloads", shell.StatusDownloadsText);
        Assert.Equal(shell.GameStatusText, shell.StatusVerificationText);
    }

    [Fact]
    public void The_status_bar_counts_installed_mods_and_shows_the_profile()
    {
        var s = CreateWithProfiles();

        Assert.Equal("2 mods · 1 enabled", s.Shell.StatusModsText);
        Assert.Equal("Profile: Default", s.Shell.StatusProfileText);
    }

    [Fact]
    public void The_status_bar_says_when_a_change_is_being_applied()
    {
        var shell = TestShell.Create();
        var changed = new List<string?>();
        shell.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        shell.MyMods.Context.IsBusy = true;

        Assert.Equal("Applying a change…", shell.StatusReadyText);
        Assert.Contains(nameof(ShellViewModel.StatusReadyText), changed);
        shell.MyMods.Context.IsBusy = false;
        Assert.Equal("Ready", shell.StatusReadyText);
    }

    [Fact]
    public async Task The_profile_drop_down_switches_through_the_preview_on_my_mods()
    {
        var s = CreateWithProfiles();
        s.Profiles.NewName = "Light";
        s.Profiles.CreateCommand.Execute(null);
        var light = s.Profiles.Profiles.Single(p => p.Name == "Light");

        Assert.True(s.Shell.CanSwitchProfile);
        s.Shell.OpenProfileSwitcherCommand.Execute(null);
        Assert.True(s.Shell.IsProfileSwitcherOpen);
        Assert.False(s.Shell.SwitchProfileCommand.CanExecute(s.Profiles.Profiles.Single(p => p.IsActive)));

        await s.Shell.SwitchProfileCommand.ExecuteAsync(light);

        Assert.False(s.Shell.IsProfileSwitcherOpen);
        Assert.Equal(PageKey.MyMods, s.Shell.CurrentPage.Key);
        Assert.Equal("Switch profile", s.MyMods.Installed.PendingTitle);
        Assert.Equal("Profile: Default", s.Shell.StatusProfileText); // nothing changes until the plan is applied
    }

    [Fact]
    public void The_profile_drop_down_points_to_the_profiles_page_when_there_is_nothing_to_switch_to()
    {
        var s = CreateWithProfiles();

        Assert.False(s.Shell.CanSwitchProfile);
        Assert.Contains("Profiles page", s.Shell.ProfileSwitcherHint, StringComparison.Ordinal);
        s.Shell.OpenProfileSwitcherCommand.Execute(null);
        s.Shell.ManageProfilesCommand.Execute(null);

        Assert.Equal(PageKey.Profiles, s.Shell.CurrentPage.Key);
        Assert.False(s.Shell.IsProfileSwitcherOpen);
    }

    [Fact]
    public void Opening_one_drop_down_closes_the_other()
    {
        var s = CreateWithProfiles();

        s.Shell.OpenGameSwitcherCommand.Execute(null);
        s.Shell.OpenProfileSwitcherCommand.Execute(null);
        Assert.False(s.Shell.IsGameSwitcherOpen);
        Assert.True(s.Shell.IsProfileSwitcherOpen);

        s.Shell.OpenGameSwitcherCommand.Execute(null);
        Assert.True(s.Shell.IsGameSwitcherOpen);
        Assert.False(s.Shell.IsProfileSwitcherOpen);
    }
}
