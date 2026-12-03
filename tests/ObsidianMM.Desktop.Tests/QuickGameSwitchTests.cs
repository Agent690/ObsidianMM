using System.IO;
using ObsidianMM.Core.Games;
using ObsidianMM.Desktop.Navigation;
using ObsidianMM.Desktop.ViewModels;
using ObsidianMM.Games;

namespace ObsidianMM.Desktop.Tests;

/// <summary>Quick game switch (DESIGN_SYSTEM.md): the top bar's game chip and the Ctrl+K palette change the game in use.</summary>
public sealed class QuickGameSwitchTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "ObsidianMM.Tests", "quickswitch-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Fact]
    public void The_game_chip_lists_the_added_games_and_switches_in_one_step()
    {
        var (shell, store) = CreateShell(withStellarBlade: true);
        Assert.Equal("Black Myth: Wukong", shell.GameContextText);
        Assert.True(shell.CanSwitchGame);

        shell.OpenGameSwitcherCommand.Execute(null);
        Assert.True(shell.IsGameSwitcherOpen);
        var sb = shell.Games.Installed.Single(i => i.Name == "Stellar Blade");
        Assert.True(shell.SwitchGameCommand.CanExecute(sb));
        shell.SwitchGameCommand.Execute(sb);

        Assert.Equal("Stellar Blade", shell.GameContextText);
        Assert.False(shell.IsGameSwitcherOpen);
        Assert.Equal(sb.Installation.Id, store.ActiveInstallationId);
    }

    [Fact]
    public void The_game_in_use_and_a_missing_game_cannot_be_chosen()
    {
        var repo = new InMemoryGameRepository();
        repo.AddInstallation(GameProfiles.BlackMythWukong, CreateWukong(), DetectionSource.Manual, null);
        repo.AddInstallation(GameProfiles.StellarBlade, Path.Combine(_root, "Unplugged", "StellarBlade"), DetectionSource.Manual, null);
        var shell = TestShell.Create(new GamesViewModel(repo, new GameScanner([]), new FakeFolderPicker()));

        var active = shell.Games.Installed.Single(i => i.IsActive);
        var missing = shell.Games.Installed.Single(i => i.Name == "Stellar Blade");

        Assert.False(shell.SwitchGameCommand.CanExecute(active));
        Assert.False(shell.SwitchGameCommand.CanExecute(missing));
        shell.SwitchGameCommand.Execute(missing);
        Assert.Equal("Black Myth: Wukong", shell.GameContextText);
        Assert.False(shell.CanSwitchGame);
    }

    [Fact]
    public void With_one_game_the_switcher_points_to_the_games_page()
    {
        var (shell, _) = CreateShell(withStellarBlade: false);

        Assert.False(shell.CanSwitchGame);
        Assert.Contains("Games page", shell.GameSwitcherHint, StringComparison.Ordinal);

        shell.OpenGameSwitcherCommand.Execute(null);
        shell.ManageGamesCommand.Execute(null);

        Assert.Equal(PageKey.Games, shell.CurrentPage.Key);
        Assert.False(shell.IsGameSwitcherOpen);
    }

    [Fact]
    public void Switching_waits_while_a_change_is_being_applied()
    {
        var (shell, _) = CreateShell(withStellarBlade: true);
        var sb = shell.Games.Installed.Single(i => i.Name == "Stellar Blade");

        shell.MyMods.Context.IsBusy = true;

        Assert.False(shell.CanSwitchGame);
        Assert.False(shell.SwitchGameCommand.CanExecute(sb));
        Assert.Contains("paused", shell.GameSwitcherHint, StringComparison.Ordinal);
        shell.SwitchGameCommand.Execute(sb);
        Assert.Equal("Black Myth: Wukong", shell.GameContextText);

        shell.MyMods.Context.IsBusy = false;
        Assert.True(shell.SwitchGameCommand.CanExecute(sb));
    }

    [Fact]
    public void The_palette_offers_to_switch_to_each_other_game()
    {
        var (shell, _) = CreateShell(withStellarBlade: true);

        shell.Palette.Open();
        shell.Palette.Query = "switch";
        Assert.Contains(shell.Palette.Results, c => c.Title == "Switch to Stellar Blade");
        Assert.DoesNotContain(shell.Palette.Results, c => c.Title == "Switch to Black Myth: Wukong");
        shell.Palette.SelectedCommand = shell.Palette.Results.Single(c => c.Title == "Switch to Stellar Blade");
        Assert.True(shell.Palette.ExecuteSelected());
        Assert.Equal("Stellar Blade", shell.GameContextText);

        // The list follows the game in use the next time the palette opens.
        shell.Palette.Open();
        shell.Palette.Query = "switch";
        Assert.Contains(shell.Palette.Results, c => c.Title == "Switch to Black Myth: Wukong");
        Assert.DoesNotContain(shell.Palette.Results, c => c.Title == "Switch to Stellar Blade");
    }

    private (ShellViewModel Shell, MemoryActiveGameStore Store) CreateShell(bool withStellarBlade)
    {
        var store = new MemoryActiveGameStore();
        var games = new GamesViewModel(new InMemoryGameRepository(), new GameScanner([]), new FakeFolderPicker(), activeStore: store);
        games.AddManual(CreateWukong());
        if (withStellarBlade)
        {
            games.AddManual(CreateStellarBlade());
        }

        return (TestShell.Create(games), store);
    }

    private string CreateWukong()
    {
        var game = Path.Combine(_root, "Wukong");
        Directory.CreateDirectory(Path.Combine(game, "b1", "Binaries", "Win64"));
        Directory.CreateDirectory(Path.Combine(game, "b1", "Content", "Paks"));
        File.WriteAllText(Path.Combine(game, "b1", "Binaries", "Win64", "b1-Win64-Shipping.exe"), "fixture");
        return game;
    }

    private string CreateStellarBlade()
    {
        var game = Path.Combine(_root, "StellarBlade");
        Directory.CreateDirectory(Path.Combine(game, "SB", "Binaries", "Win64"));
        Directory.CreateDirectory(Path.Combine(game, "SB", "Content", "Paks"));
        File.WriteAllText(Path.Combine(game, "SB", "Binaries", "Win64", "SB-Win64-Shipping.exe"), "fixture");
        return game;
    }

    private sealed class MemoryActiveGameStore : IActiveGameStore
    {
        public long? ActiveInstallationId { get; set; }
    }
}
