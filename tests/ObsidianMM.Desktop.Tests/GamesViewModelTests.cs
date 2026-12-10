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
        // Junctions made by the BUG-040 tests are removed first, so the recursive delete never meets one.
        var link = Path.Combine(_root, "Link");
        if (Directory.Exists(link))
        {
            Directory.Delete(link);
        }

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
    public async Task Found_and_added_games_open_the_validated_folder_and_copy_the_full_path()
    {
        var (scanner, game) = CreateSteamFixture();
        var shell = new RecordingShellActions();
        var vm = new GamesViewModel(new InMemoryGameRepository(), scanner, new FakeFolderPicker(), shell: shell);

        await vm.ScanAsync();
        var found = Assert.Single(vm.Found);
        Assert.True(found.CanOpenFolder);
        found.OpenFolderCommand.Execute(null);
        found.AddCommand.Execute(null);
        var installed = Assert.Single(vm.Installed);
        Assert.True(installed.CanOpenFolder);
        installed.OpenFolderCommand.Execute(null);
        vm.CopyPathCommand.Execute(installed.RootPath);

        Assert.Equal([game, game], shell.Opened);
        Assert.Equal(game, shell.Copied);
    }

    [Fact]
    public async Task Removed_or_rejected_game_folders_cannot_be_opened()
    {
        var (scanner, game) = CreateSteamFixture();
        var shell = new RecordingShellActions();
        var vm = new GamesViewModel(new InMemoryGameRepository(), scanner, new FakeFolderPicker(), shell: shell);

        await vm.ScanAsync();
        var found = Assert.Single(vm.Found);
        File.Delete(Path.Combine(game, "b1", "Binaries", "Win64", "b1-Win64-Shipping.exe"));
        found.OpenFolderCommand.Execute(null);
        Assert.Contains("no longer available", vm.StatusMessage, StringComparison.Ordinal);

        await vm.ScanAsync();
        var rejected = Assert.Single(vm.Rejected);
        Assert.False(rejected.CanOpenFolder);
        Assert.False(rejected.OpenFolderCommand.CanExecute(null));
        Assert.Empty(shell.Opened);
    }

    private sealed class RecordingShellActions : IShellActions
    {
        public List<string> Opened { get; } = [];

        public string? Copied { get; private set; }

        public string? LaunchGame(KnownInstallation installation, GameProfile profile) =>
            throw new InvalidOperationException("The Games folder commands must never launch a game.");

        public void OpenFolder(string path) => Opened.Add(path);

        public void CopyText(string text) => Copied = text;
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
    // ───────────────────────────── Phase 18: a second game ─────────────────────────────

    private string CreateStellarBlade(string relative)
    {
        var game = Path.Combine(_root, relative);
        Directory.CreateDirectory(Path.Combine(game, "SB", "Binaries", "Win64"));
        Directory.CreateDirectory(Path.Combine(game, "SB", "Content", "Paks"));
        File.WriteAllText(Path.Combine(game, "SB", "Binaries", "Win64", "SB-Win64-Shipping.exe"), "fixture");
        return game;
    }

    [Fact]
    public void Adding_a_folder_by_hand_recognises_stellar_blade()
    {
        var repo = new InMemoryGameRepository();
        var vm = TestShell.CreateGames(repo);

        vm.AddManual(CreateStellarBlade("StellarBlade"));

        Assert.Equal(GameProfiles.StellarBlade.AdapterId, Assert.Single(repo.ListInstallations()).AdapterId);
        Assert.Equal("Stellar Blade", vm.ActiveGameName);
    }

    [Fact]
    public void A_folder_inside_stellar_blade_is_named_and_the_real_root_suggested()
    {
        var game = CreateStellarBlade("SBInside");
        var vm = TestShell.CreateGames(new InMemoryGameRepository());

        vm.AddManual(Path.Combine(game, "SB", "Binaries"));

        Assert.True(vm.HasSuggestion);
        Assert.Contains("inside a Stellar Blade install", vm.StatusMessage, StringComparison.Ordinal);
    }

    [Fact]
    public void An_unrelated_folder_lists_every_supported_game()
    {
        var folder = Path.Combine(_root, "NotAGame");
        Directory.CreateDirectory(folder);
        var vm = TestShell.CreateGames(new InMemoryGameRepository());

        vm.AddManual(folder);

        Assert.False(vm.HasSuggestion);
        Assert.Contains("Black Myth: Wukong, Stellar Blade", vm.StatusMessage, StringComparison.Ordinal);
    }

    [Fact]
    public void With_two_games_the_user_chooses_which_one_every_page_uses_and_it_is_remembered()
    {
        var repo = new InMemoryGameRepository();
        var store = new MemoryActiveGameStore();
        var vm = new GamesViewModel(repo, new GameScanner([]), new FakeFolderPicker(), activeStore: store);
        vm.AddManual(CreateGame("Wukong"));
        Assert.All(vm.Installed, i => Assert.False(i.CanUse)); // one game: nothing to choose
        vm.AddManual(CreateStellarBlade("StellarBlade"));

        Assert.Equal("Black Myth: Wukong", vm.ActiveGameName); // adding a game does not switch to it
        var sb = vm.Installed.Single(i => i.Name == "Stellar Blade");
        Assert.True(sb.CanUse);
        Assert.True(vm.Installed.Single(i => i.Name == "Black Myth: Wukong").ShowActiveChip);

        var changed = new List<string?>();
        vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
        var gameChanged = 0;
        vm.ActiveGameChanged += (_, _) => gameChanged++;
        sb.UseCommand.Execute(null);

        Assert.Equal("Stellar Blade", vm.ActiveGameName);
        Assert.Equal(GameProfiles.StellarBlade.AdapterId, ((IActiveGame)vm).ActiveInstallation!.AdapterId);
        Assert.Contains(nameof(GamesViewModel.ActiveGameName), changed);
        Assert.True(gameChanged > 0);
        Assert.Equal(sb.Installation.Id, store.ActiveInstallationId);
        Assert.Contains("Now working on Stellar Blade", vm.StatusMessage, StringComparison.Ordinal);

        // A new session starts on the remembered game.
        var again = new GamesViewModel(repo, new GameScanner([]), new FakeFolderPicker(), activeStore: store);
        Assert.Equal("Stellar Blade", again.ActiveGameName);
    }

    [Fact]
    public void A_remembered_game_whose_folder_is_gone_falls_back_to_a_present_one()
    {
        var repo = new InMemoryGameRepository();
        var wukong = repo.AddInstallation(GameProfiles.BlackMythWukong, CreateGame("Wukong"), DetectionSource.Manual, null);
        var gone = repo.AddInstallation(GameProfiles.StellarBlade, Path.Combine(_root, "Unplugged", "StellarBlade"), DetectionSource.Manual, null);
        var store = new MemoryActiveGameStore { ActiveInstallationId = gone.Id };

        var vm = new GamesViewModel(repo, new GameScanner([]), new FakeFolderPicker(), activeStore: store);

        Assert.Equal(wukong.Id, ((IActiveGame)vm).ActiveInstallation!.Id);
        Assert.False(vm.Installed.Single(i => i.Installation.Id == gone.Id).CanUse);
    }

    private sealed class MemoryActiveGameStore : IActiveGameStore
    {
        public long? ActiveInstallationId { get; set; }
    }

    [Fact]
    public void Same_folder_through_a_junction_is_not_added_twice()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var game = CreateGame(Path.Combine("Real", "BlackMythWukong"));
        var link = Junction("Link", Path.Combine(_root, "Real"));
        var repo = new InMemoryGameRepository();
        var vm = TestShell.CreateGames(repo);

        vm.AddManual(game);
        vm.AddManual(Path.Combine(link, "BlackMythWukong"));

        Assert.Equal(game, Assert.Single(repo.ListInstallations()).RootPath);
        Assert.Contains("already added", vm.StatusMessage, StringComparison.Ordinal);
    }

    [Fact]
    public void A_move_onto_a_folder_another_installation_uses_is_refused()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var game = CreateGame(Path.Combine("Real", "BlackMythWukong"));
        var link = Junction("Link", Path.Combine(_root, "Real"));
        var repo = new InMemoryGameRepository();
        repo.AddInstallation(GameProfiles.BlackMythWukong, game, DetectionSource.Manual, null);
        var old = Path.Combine(_root, "OldDrive", "BlackMythWukong");
        var moved = repo.AddInstallation(GameProfiles.BlackMythWukong, old, DetectionSource.Manual, null);
        var vm = TestShell.CreateGames(repo);

        vm.ConfirmMove(moved.Id, Path.Combine(link, "BlackMythWukong"));

        Assert.Equal(old, repo.ListInstallations().Single(i => i.Id == moved.Id).RootPath);
        Assert.Contains("already added", vm.StatusMessage, StringComparison.Ordinal);
    }

    // Design V2 Games (kit screen 02): section headings carry their counts.

    [Fact]
    public async Task Game_cards_show_the_games_initials_on_their_cover_tile()
    {
        var (scanner, _) = CreateSteamFixture();
        var vm = TestShell.CreateGames(new InMemoryGameRepository(), scanner);
        await vm.ScanAsync();
        Assert.Equal("BW", vm.Found[0].Initials);

        vm.Found[0].AddCommand.Execute(null);

        Assert.Equal("BW", Assert.Single(vm.Installed).Initials);
    }

    [Fact]
    public async Task Section_headings_count_their_games()
    {
        var (scanner, _) = CreateSteamFixture();
        var vm = TestShell.CreateGames(new InMemoryGameRepository(), scanner);
        Assert.Equal("Your games", vm.YourGamesTitle);

        await vm.ScanAsync();

        Assert.Equal("Found on this PC · 1", vm.FoundTitle);

        vm.Found[0].AddCommand.Execute(null);

        Assert.Equal("Your games · 1", vm.YourGamesTitle);
        Assert.Equal("Found on this PC", vm.FoundTitle);
        Assert.Equal("Found but not usable", vm.RejectedTitle);
    }

    private string Junction(string name, string target)
    {
        var link = Path.Combine(_root, name);
        var psi = new System.Diagnostics.ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{target}\"") { CreateNoWindow = true, UseShellExecute = false };
        using (var p = System.Diagnostics.Process.Start(psi)!)
        {
            p.WaitForExit();
            Assert.Equal(0, p.ExitCode);
        }

        return link;
    }
}
