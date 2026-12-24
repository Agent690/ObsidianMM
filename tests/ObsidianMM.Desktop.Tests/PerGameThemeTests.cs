using System.Data.Common;
using ObsidianMM.Core.Appearance;
using ObsidianMM.Desktop.ViewModels;

namespace ObsidianMM.Desktop.Tests;

/// <summary>An optional theme per game (DESIGN_SYSTEM.md: "persisted global and optional per-game preference").</summary>
public class PerGameThemeTests
{
    private static (AppearanceViewModel Vm, FakeSettingsStore Store, FakeThemeApplier Applier, MemoryGameThemeStore Games) Create()
    {
        var store = new FakeSettingsStore();
        var applier = new FakeThemeApplier();
        var games = new MemoryGameThemeStore();
        return (new AppearanceViewModel(store, applier, games), store, applier, games);
    }

    [Fact]
    public void A_theme_chosen_for_one_game_is_used_only_while_that_game_is_in_use()
    {
        var (vm, store, applier, games) = Create();
        vm.UseGame("wukong", "Black Myth: Wukong");
        Assert.True(vm.HasGame);
        Assert.Equal("Use this theme only for Black Myth: Wukong", vm.GameThemeText);

        vm.SelectedTheme = vm.Themes.Single(t => t.Id == "crimson");
        vm.UseThemeForGameOnly = true;
        vm.ApplyCommand.Execute(null);

        Assert.Equal("crimson", games.Load("wukong"));
        Assert.Equal(ThemeCatalog.DefaultId, store.Stored.ThemeId); // the theme for every other game is unchanged
        Assert.False(vm.IsDirty);

        vm.UseGame("stellarblade", "Stellar Blade");
        Assert.Equal(ThemeCatalog.DefaultId, applier.Current!.ThemeId);
        Assert.Equal(ThemeCatalog.DefaultId, vm.SelectedTheme.Id);
        Assert.False(vm.UseThemeForGameOnly);
        Assert.False(vm.IsDirty);

        vm.UseGame("wukong", "Black Myth: Wukong");
        Assert.Equal("crimson", applier.Current!.ThemeId);
        Assert.Equal("crimson", vm.SelectedTheme.Id);
        Assert.True(vm.UseThemeForGameOnly);
        Assert.False(vm.IsDirty);
    }

    [Fact]
    public void Resetting_other_appearance_preferences_preserves_the_saved_game_theme()
    {
        var (vm, store, applier, games) = Create();
        games.Save("wukong", "neon");
        vm.UseGame("wukong", "Black Myth: Wukong");
        vm.UiScale = 140;
        vm.Apply();

        vm.ResetCommand.Execute(null);

        Assert.Equal("neon", applier.Current!.ThemeId);
        Assert.True(vm.UseThemeForGameOnly);
        Assert.Equal(AppearanceSettings.DefaultUiScale, vm.UiScale);
        Assert.Equal(140, store.Stored.UiScale);
        vm.Apply();
        Assert.Equal("neon", games.Load("wukong"));
        Assert.Equal(ThemeCatalog.DefaultId, store.Stored.ThemeId);
    }

    [Fact]
    public void Other_settings_stay_shared_by_every_game()
    {
        var (vm, store, _, games) = Create();
        vm.UseGame("wukong", "Black Myth: Wukong");

        vm.SelectedTheme = vm.Themes.Single(t => t.Id == "imperial");
        vm.UseThemeForGameOnly = true;
        vm.Compact = true;
        vm.DisplayDetail = AppearanceDetail.Simple;
        vm.ApplyCommand.Execute(null);

        Assert.True(store.Stored.Compact);
        Assert.Equal(AppearanceDetail.Simple, store.Stored.DisplayDetail);
        Assert.Equal(ThemeCatalog.DefaultId, store.Stored.ThemeId);
        Assert.Equal("imperial", games.Load("wukong"));

        vm.UseGame("stellarblade", "Stellar Blade");
        Assert.True(vm.Compact);
        Assert.Equal(AppearanceDetail.Simple, vm.DisplayDetail);
    }

    [Fact]
    public void Turning_the_game_theme_off_previews_the_shared_theme_and_apply_forgets_it()
    {
        var (vm, store, applier, games) = Create();
        games.Save("wukong", "neon");
        vm.UseGame("wukong", "Black Myth: Wukong");
        Assert.Equal("neon", applier.Current!.ThemeId);

        vm.UseThemeForGameOnly = false;

        Assert.Equal(ThemeCatalog.DefaultId, vm.SelectedTheme.Id);
        Assert.Equal(ThemeCatalog.DefaultId, applier.Current!.ThemeId);
        Assert.True(vm.IsDirty);
        vm.ApplyCommand.Execute(null);
        Assert.Null(games.Load("wukong"));
        Assert.Equal(ThemeCatalog.DefaultId, store.Stored.ThemeId);
    }

    [Fact]
    public void Cancel_brings_back_the_game_theme()
    {
        var (vm, _, applier, games) = Create();
        games.Save("wukong", "titanium");
        vm.UseGame("wukong", "Black Myth: Wukong");

        vm.SelectedTheme = vm.Themes.Single(t => t.Id == "phantom");
        vm.UseThemeForGameOnly = false;
        vm.CancelCommand.Execute(null);

        Assert.Equal("titanium", vm.SelectedTheme.Id);
        Assert.True(vm.UseThemeForGameOnly);
        Assert.Equal("titanium", applier.Current!.ThemeId);
        Assert.False(vm.IsDirty);
    }

    [Fact]
    public void Without_a_game_or_with_an_unknown_saved_theme_the_shared_theme_is_used()
    {
        var (vm, _, applier, games) = Create();
        Assert.False(vm.HasGame);

        games.Save("wukong", "no-such-theme");
        vm.UseGame("wukong", "Black Myth: Wukong");

        Assert.Equal(ThemeCatalog.DefaultId, applier.Current!.ThemeId);
        Assert.False(vm.UseThemeForGameOnly);

        vm.UseGame(null, null);
        Assert.False(vm.HasGame);
    }

    [Fact]
    public void Switching_game_discards_a_preview_that_was_not_applied()
    {
        var (vm, store, applier, _) = Create();
        vm.UseGame("wukong", "Black Myth: Wukong");
        vm.SelectedTheme = vm.Themes.Single(t => t.Id == "celestial");
        Assert.True(vm.IsDirty);

        vm.UseGame("stellarblade", "Stellar Blade");

        Assert.False(vm.IsDirty);
        Assert.Equal(ThemeCatalog.DefaultId, applier.Current!.ThemeId);
        Assert.Equal(ThemeCatalog.DefaultId, store.Stored.ThemeId);
    }

    [Fact]
    public void Without_a_game_theme_store_the_option_is_not_offered()
    {
        var vm = new AppearanceViewModel(new FakeSettingsStore(), new FakeThemeApplier());

        vm.UseGame("wukong", "Black Myth: Wukong");

        Assert.False(vm.HasGame);
    }

    [Fact]
    public void A_failed_theme_read_uses_the_shared_theme_and_keeps_the_saved_override()
    {
        var (vm, store, applier, games) = Create();
        games.Save("wukong", "neon");
        vm.UseGame("stellarblade", "Stellar Blade");
        vm.UiScale = 140;
        games.FailRead = true;

        vm.UseGame("wukong", "Black Myth: Wukong");

        Assert.Contains("Could not read", vm.StatusMessage);
        Assert.Contains("discarded", vm.StatusMessage);
        Assert.False(vm.HasGame);
        Assert.Equal(ThemeCatalog.DefaultId, applier.Current!.ThemeId);
        Assert.Equal(AppearanceSettings.DefaultUiScale, vm.UiScale);
        vm.Compact = true;
        vm.ApplyCommand.Execute(null);
        Assert.True(store.Stored.Compact);

        games.FailRead = false;
        vm.UseGame("stellarblade", "Stellar Blade");
        vm.UseGame("wukong", "Black Myth: Wukong");
        Assert.Equal("neon", applier.Current!.ThemeId);
        Assert.True(vm.HasGame);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_failed_game_theme_save_keeps_the_saved_shared_settings(bool retry)
    {
        var (vm, store, applier, games) = Create();
        games.Save("wukong", "neon");
        vm.UseGame("wukong", "Black Myth: Wukong");
        vm.SelectedTheme = vm.Themes.Single(t => t.Id == "crimson");
        vm.UiScale = 140;
        games.FailWrite = true;

        vm.ApplyCommand.Execute(null);

        Assert.Contains("Shared appearance saved", vm.StatusMessage);
        Assert.Equal(store.Stored, vm.SavedSettings);
        Assert.Equal(140, vm.SavedSettings.UiScale);
        Assert.Equal(1, store.SaveCount);
        Assert.Equal("neon", games.Load("wukong"));
        Assert.True(vm.IsDirty);
        if (retry)
        {
            games.FailWrite = false;
            vm.ApplyCommand.Execute(null);
            Assert.Equal("crimson", games.Load("wukong"));
            Assert.Equal("crimson", applier.Current!.ThemeId);
            Assert.Equal(1, store.SaveCount);
        }
        else
        {
            vm.CancelCommand.Execute(null);
            Assert.Equal("neon", applier.Current!.ThemeId);
            Assert.Equal(140, vm.UiScale);
        }

        Assert.False(vm.IsDirty);
    }

    [Fact]
    public void Applying_only_a_shared_setting_does_not_write_the_game_theme()
    {
        var (vm, store, _, games) = Create();
        games.Save("wukong", "neon");
        vm.UseGame("wukong", "Black Myth: Wukong");
        games.FailWrite = true;
        vm.Compact = true;

        vm.ApplyCommand.Execute(null);

        Assert.True(store.Stored.Compact);
        Assert.Equal("neon", games.Load("wukong"));
        Assert.False(vm.IsDirty);
    }

    private sealed class ThemeStoreException : DbException;

    private sealed class MemoryGameThemeStore : IGameThemeStore
    {
        private readonly Dictionary<string, string> _themes = [];

        public bool FailRead { get; set; }

        public bool FailWrite { get; set; }

        public string? Load(string gameId) => FailRead ? throw new ThemeStoreException() : _themes.GetValueOrDefault(gameId);

        public void Save(string gameId, string? themeId)
        {
            if (FailWrite)
            {
                throw new ThemeStoreException();
            }

            if (themeId is null)
            {
                _themes.Remove(gameId);
            }
            else
            {
                _themes[gameId] = themeId;
            }
        }
    }
}
