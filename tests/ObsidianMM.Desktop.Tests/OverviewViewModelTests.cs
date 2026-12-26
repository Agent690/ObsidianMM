using ObsidianMM.Application.Mods;
using ObsidianMM.Core.Games;
using ObsidianMM.Deployment;
using ObsidianMM.Desktop.Navigation;
using ObsidianMM.Desktop.ViewModels;
using ObsidianMM.Games;
using ObsidianMM.Games.Classification;

namespace ObsidianMM.Desktop.Tests;

public class OverviewViewModelTests
{
    private static readonly KnownInstallation Game = new(5, GameProfiles.BlackMythWukong.AdapterId, @"C:\Games\Fixture", DetectionSource.Steam, "1");

    private static (OverviewViewModel Overview, MyModsViewModel MyMods, List<PageKey> Visited, Verification Verification) Create(KnownInstallation? game)
    {
        var verification = new Verification();
        var active = new TestActiveGame(game);
        var myMods = new MyModsViewModel(new FakeStager(), new FakeFilePicker(), new ArchiveClassificationQuery(new UnrealPackageClassifier(), GameProfiles.All), active,
            null, null, null, null, verification);
        var visited = new List<PageKey>();
        return (new OverviewViewModel(active, myMods, visited.Add), myMods, visited, verification);
    }

    [Fact]
    public void The_overview_page_has_content_instead_of_a_planned_phase_placeholder()
    {
        var shell = TestShell.Create();

        var page = shell.Pages.Single(p => p.Key == PageKey.Overview);

        Assert.True(page.HasBody);
        Assert.IsType<OverviewViewModel>(page.Body);
        Assert.Same(shell.Overview, page.Body);
    }

    [Fact]
    public void Without_a_game_the_first_step_is_to_add_one()
    {
        var (overview, _, visited, _) = Create(null);

        Assert.False(overview.HasGame);
        var step = Assert.Single(overview.Steps);
        Assert.Equal("Add your game", step.Title);

        step.Command.Execute(null);

        Assert.Equal(PageKey.Games, Assert.Single(visited));
    }

    [Fact]
    public void An_unverified_game_says_installs_are_a_dry_run_and_offers_the_check_first()
    {
        var (overview, _, visited, _) = Create(Game);

        Assert.True(overview.HasGame);
        Assert.Equal("Black Myth: Wukong", overview.GameName);
        Assert.Contains("dry run", overview.VerificationText, StringComparison.Ordinal);
        Assert.Equal("Not verified on this PC", overview.StatusText);

        var first = overview.Steps[0];
        Assert.StartsWith("Verify Black Myth: Wukong", first.Title, StringComparison.Ordinal);
        first.Command.Execute(null);
        Assert.Equal(PageKey.MyMods, Assert.Single(visited));
    }

    // Original Glass kit (mixed with Violet Unified rules): a game header with a cover tile, and tiles with icons.

    [Fact]
    public void The_cover_tile_shows_the_games_initials_instead_of_licensed_art()
    {
        var (overview, _, _, _) = Create(Game);

        Assert.Equal("BW", overview.GameInitials);
        Assert.Equal(string.Empty, Create(null).Overview.GameInitials);
    }

    [Fact]
    public void Every_summary_tile_has_an_icon()
    {
        var (overview, _, _, _) = Create(Game);

        Assert.NotEmpty(overview.Tiles);
        Assert.All(overview.Tiles, t => Assert.False(string.IsNullOrEmpty(t.Icon)));
        Assert.Equal("\uE7B8", overview.Tiles.Single(t => t.Label == "Installed mods").Icon);
    }

    [Fact]
    public void Needs_you_counts_what_is_waiting()
    {
        var (overview, _, _, _) = Create(Game);

        Assert.True(overview.Steps.Count >= 2);
        Assert.Equal($"Needs you · {overview.Steps.Count}", overview.NeedsYouTitle);
    }

    [Fact]
    public void Without_a_game_needs_you_counts_the_one_step()
    {
        var (overview, _, _, _) = Create(null);

        Assert.Equal("Needs you · 1", overview.NeedsYouTitle);
    }

    [Fact]
    public void A_game_without_mods_suggests_checking_an_archive()
    {
        var (overview, _, _, _) = Create(Game);

        Assert.Contains(overview.Steps, s => s.Title == "Check a mod archive");
    }

    [Fact]
    public async Task Verifying_the_game_updates_the_status_and_the_steps()
    {
        var (overview, myMods, _, _) = Create(Game);

        myMods.Verification.PreviewVerificationCommand.Execute(null);
        myMods.Verification.VerificationApproved = true;
        await myMods.Verification.RunVerificationCommand.ExecuteAsync(null);

        Assert.Equal("Verified on this PC", overview.StatusText);
        Assert.DoesNotContain("dry run", overview.VerificationText, StringComparison.Ordinal);
        Assert.DoesNotContain(overview.Steps, s => s.Title.StartsWith("Verify", StringComparison.Ordinal));
    }

    [Fact]
    public void Choosing_another_game_refreshes_the_overview()
    {
        var verification = new Verification();
        var active = new TestActiveGame(null);
        var myMods = new MyModsViewModel(new FakeStager(), new FakeFilePicker(), new ArchiveClassificationQuery(new UnrealPackageClassifier(), GameProfiles.All), active,
            null, null, null, null, verification);
        var overview = new OverviewViewModel(active, myMods, _ => { });
        Assert.False(overview.HasGame);

        active.Switch(Game);

        Assert.True(overview.HasGame);
        Assert.Equal("Black Myth: Wukong", overview.GameName);
    }

    [Fact]
    public void The_top_bar_shows_the_game_status_instead_of_unknown()
    {
        var active = new TestActiveGame(Game);
        var myMods = new MyModsViewModel(new FakeStager(), new FakeFilePicker(), new ArchiveClassificationQuery(new UnrealPackageClassifier(), GameProfiles.All), active,
            null, null, null, null, new Verification());

        var shell = TestShell.Create(myMods: myMods);

        Assert.Equal("Not verified on this PC", shell.GameStatusText);
    }

    private sealed class Verification : IGameVerification
    {
        private GameVerificationRecord? _record;

        public VerificationStatus GetStatus(KnownInstallation installation) =>
            GameVerificationRules.Evaluate(GameProfiles.BlackMythWukong, _record, "fp");

        public VerificationPreview Preview(KnownInstallation installation) => new(["Back up the mods folder."], []);

        public Task<VerificationReport> RunAsync(KnownInstallation installation, CancellationToken cancellationToken)
        {
            _record = new GameVerificationRecord(1, installation.Id, GameProfiles.BlackMythWukong.AdapterId, "fp", "1", DateTimeOffset.UtcNow, @"C:\backup", null);
            return Task.FromResult(new VerificationReport(true, [new VerificationStep("Backup", true, "ok")], _record));
        }

        public void ConfirmLoad(KnownInstallation installation) => _record = _record! with { LoadConfirmedUtc = DateTimeOffset.UtcNow };

        public void Revoke(KnownInstallation installation) => _record = null;
    }
}
