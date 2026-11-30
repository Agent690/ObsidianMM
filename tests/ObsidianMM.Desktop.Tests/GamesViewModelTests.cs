using System.IO;
using ObsidianMM.Core.Games;
using ObsidianMM.Desktop.Navigation;
using ObsidianMM.Desktop.ViewModels;
using ObsidianMM.Games;
using ObsidianMM.Games.Steam;

namespace ObsidianMM.Desktop.Tests;

public sealed class GamesViewModelTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "ObsidianMM.Tests", "gamesvm-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    private string CreateGame(string relative)
    {
        var game = Path.Combine(_root, relative);
        Directory.CreateDirectory(Path.Combine(game, "b1", "Binaries", "Win64"));
        Directory.CreateDirectory(Path.Combine(game, "b1", "Content", "Paks"));
        File.WriteAllText(Path.Combine(game, "b1", "Binaries", "Win64", "b1-Win64-Shipping.exe"), "fixture");
        return game;
    }

    private (GameScanner Scanner, string GameRoot) CreateSteamFixture()
    {
        var steam = Path.Combine(_root, "Steam");
        var apps = Path.Combine(steam, "steamapps");
        Directory.CreateDirectory(apps);
        File.WriteAllText(Path.Combine(apps, "appmanifest_2358720.acf"), "\"AppState\" { \"installdir\" \"BlackMythWukong\" \"buildid\" \"55\" }");
        var game = CreateGame(Path.Combine("Steam", "steamapps", "common", "BlackMythWukong"));
        return (new GameScanner([new SteamDetector(new FixedSteamRootLocator(steam))]), game);
    }

    [Fact]
    public void Starts_empty_and_honest_without_scanning()
    {
        var repo = new InMemoryGameRepository();
        var vm = TestShell.CreateGames(repo);

        Assert.False(vm.HasInstalled);
        Assert.False(vm.HasFound);
        Assert.Contains("Not scanned yet", vm.LastScanText, StringComparison.Ordinal);
        Assert.Empty(repo.Recorded);
        Assert.Null(vm.ActiveGameName);
    }

    [Fact]
    public async Task Scan_lists_found_games_but_adds_nothing_until_confirmed()
    {
        var (scanner, game) = CreateSteamFixture();
        var repo = new InMemoryGameRepository();
        var vm = TestShell.CreateGames(repo, scanner);

        await vm.ScanAsync();

        var found = Assert.Single(vm.Found);
        Assert.Equal(game, found.RootPath);
        Assert.Empty(repo.ListInstallations());
        Assert.Single(repo.Recorded);

        found.AddCommand.Execute(null);

        var added = Assert.Single(repo.ListInstallations());
        Assert.Equal(game, added.RootPath);
        Assert.Equal(DetectionSource.Steam, added.Source);
        Assert.Equal("55", added.BuildId);
        Assert.Empty(vm.Found);
        Assert.Equal("Black Myth: Wukong", vm.ActiveGameName);
    }

    [Fact]
    public async Task Adding_rechecks_the_folder_first()
    {
        var (scanner, game) = CreateSteamFixture();
        var repo = new InMemoryGameRepository();
        var vm = TestShell.CreateGames(repo, scanner);
        await vm.ScanAsync();

        // The folder changes between scan and confirmation.
        File.Delete(Path.Combine(game, "b1", "Binaries", "Win64", "b1-Win64-Shipping.exe"));
        vm.Found[0].AddCommand.Execute(null);

        Assert.Empty(repo.ListInstallations());
        Assert.Contains("no longer valid", vm.StatusMessage, StringComparison.Ordinal);
    }

    [Fact]
    public void Manual_folder_is_validated_and_added()
    {
        var game = CreateGame("ManualGame");
        var repo = new InMemoryGameRepository();
        var vm = TestShell.CreateGames(repo, picker: new FakeFolderPicker(game));

        vm.AddFolderCommand.Execute(null);

        Assert.Equal(DetectionSource.Manual, Assert.Single(repo.ListInstallations()).Source);
    }

    [Fact]
    public void Manual_subfolder_offers_the_root_and_adds_only_when_accepted()
    {
        var game = CreateGame("ManualGame");
        var repo = new InMemoryGameRepository();
        var vm = TestShell.CreateGames(repo, picker: new FakeFolderPicker(Path.Combine(game, "b1")));

        vm.AddFolderCommand.Execute(null);

        Assert.Empty(repo.ListInstallations());
        Assert.True(vm.HasSuggestion);
        Assert.Contains(game, vm.SuggestionText, StringComparison.Ordinal);

        vm.UseSuggestionCommand.Execute(null);

        Assert.Equal(game, Assert.Single(repo.ListInstallations()).RootPath);
        Assert.False(vm.HasSuggestion);
    }

    [Fact]
    public void Cancelled_folder_picker_changes_nothing()
    {
        var repo = new InMemoryGameRepository();
        var vm = TestShell.CreateGames(repo, picker: new FakeFolderPicker(null));

        vm.AddFolderCommand.Execute(null);

        Assert.Empty(repo.ListInstallations());
        Assert.Equal(string.Empty, vm.StatusMessage);
    }

    [Fact]
    public void Duplicate_add_is_reported_not_thrown()
    {
        var game = CreateGame("ManualGame");
        var repo = new InMemoryGameRepository();
        var vm = TestShell.CreateGames(repo);

        vm.AddManual(game);
        vm.AddManual(game);

        Assert.Single(repo.ListInstallations());
        Assert.Contains("already added", vm.StatusMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Moved_game_needs_confirmation_then_updates_the_path()
    {
        var (scanner, newRoot) = CreateSteamFixture();
        var repo = new InMemoryGameRepository();
        repo.AddInstallation(GameProfiles.BlackMythWukong, Path.Combine(_root, "OldDrive", "BlackMythWukong"), DetectionSource.Steam, null);
        var vm = TestShell.CreateGames(repo, scanner);

        Assert.Equal(InstallationStatus.Missing, Assert.Single(vm.Installed).Status);

        await vm.ScanAsync();
        var item = Assert.Single(vm.Installed);
        Assert.Equal(InstallationStatus.Moved, item.Status);
        Assert.True(item.CanConfirmMove);
        Assert.NotEqual(newRoot, repo.ListInstallations()[0].RootPath);

        item.ConfirmMoveCommand.Execute(null);

        Assert.Equal(newRoot, repo.ListInstallations()[0].RootPath);
        Assert.Equal(InstallationStatus.Present, Assert.Single(vm.Installed).Status);
    }

    [Fact]
    public void Shell_context_bar_follows_the_active_game()
    {
        var game = CreateGame("ManualGame");
        var games = TestShell.CreateGames();
        var shell = TestShell.Create(games);
        Assert.Equal("No game selected", shell.GameContextText);

        var raised = false;
        shell.PropertyChanged += (_, e) => raised |= e.PropertyName == nameof(ShellViewModel.GameContextText);
        games.AddManual(game);

        Assert.True(raised);
        Assert.Equal("Black Myth: Wukong", shell.GameContextText);
        Assert.Same(games, shell.Pages.Single(p => p.Key == PageKey.Games).Body);
    }
}
