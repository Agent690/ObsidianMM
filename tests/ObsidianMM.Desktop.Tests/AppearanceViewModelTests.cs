using System.IO;
using System.Windows.Media;
using System.Windows.Media.Effects;
using ObsidianMM.Core.Appearance;
using ObsidianMM.Desktop.Navigation;
using ObsidianMM.Desktop.Themes;
using ObsidianMM.Desktop.ViewModels;

namespace ObsidianMM.Desktop.Tests;

public class AppearanceViewModelTests
{
    private static (AppearanceViewModel Vm, FakeSettingsStore Store, FakeThemeApplier Applier) Create(AppearanceSettings? saved = null)
    {
        var store = new FakeSettingsStore(saved);
        var applier = new FakeThemeApplier();
        return (new AppearanceViewModel(store, applier), store, applier);
    }

    [Fact]
    public void Applies_saved_settings_at_startup_without_saving()
    {
        var saved = new AppearanceSettings("imperial", 60, false);
        var (vm, store, applier) = Create(saved);

        Assert.Equal(saved, applier.Current);
        Assert.Equal("imperial", vm.SelectedTheme.Id);
        Assert.False(vm.IsDirty);
        Assert.Equal(0, store.SaveCount);
    }

    [Fact]
    public void Offers_all_seven_themes()
    {
        var (vm, _, _) = Create();
        Assert.Equal(ThemeCatalog.All.Select(t => t.Id), vm.Themes.Select(t => t.Id));
    }

    [Fact]
    public void Selecting_a_theme_previews_live_but_does_not_save()
    {
        var (vm, store, applier) = Create();

        vm.SelectedTheme = vm.Themes.Single(t => t.Id == "neon");

        Assert.Equal("neon", applier.Current!.ThemeId);
        Assert.True(vm.IsDirty);
        Assert.True(vm.ApplyCommand.CanExecute(null));
        Assert.Equal(0, store.SaveCount);
    }

    [Fact]
    public void Apply_saves_the_preview()
    {
        var (vm, store, _) = Create();
        vm.SelectedTheme = vm.Themes.Single(t => t.Id == "crimson");
        vm.GlowIntensity = 80;

        vm.ApplyCommand.Execute(null);

        Assert.Equal(new AppearanceSettings("crimson", 80, false), store.Stored);
        Assert.False(vm.IsDirty);
        Assert.False(vm.ApplyCommand.CanExecute(null));
    }

    [Fact]
    public void Cancel_restores_and_reapplies_the_saved_settings()
    {
        var saved = new AppearanceSettings("titanium", 30, false);
        var (vm, store, applier) = Create(saved);
        vm.SelectedTheme = vm.Themes.Single(t => t.Id == "phantom");
        vm.ReducedEffects = true;

        vm.CancelCommand.Execute(null);

        Assert.Equal(saved, vm.PreviewSettings);
        Assert.Equal(saved, applier.Current);
        Assert.False(vm.IsDirty);
        Assert.Equal(0, store.SaveCount);
    }

    [Fact]
    public void Reset_previews_defaults_without_saving()
    {
        var (vm, store, applier) = Create(new AppearanceSettings("celestial", 90, true));

        vm.ResetCommand.Execute(null);

        Assert.Equal(AppearanceSettings.Default, vm.PreviewSettings);
        Assert.Equal(AppearanceSettings.Default, applier.Current);
        Assert.True(vm.IsDirty);
        Assert.Equal(0, store.SaveCount);
    }

    [Fact]
    public void Save_failure_keeps_the_preview_and_reports_it()
    {
        var (vm, store, _) = Create();
        store.FailWith = new IOException("disk full");
        vm.SelectedTheme = vm.Themes.Single(t => t.Id == "neon");

        vm.Apply();

        Assert.True(vm.IsDirty);
        Assert.Contains("disk full", vm.StatusMessage, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(-10, 0)]
    [InlineData(250, 100)]
    public void Glow_is_clamped(int input, int expected)
    {
        var (vm, _, _) = Create();
        vm.GlowIntensity = input;
        Assert.Equal(expected, vm.GlowIntensity);
    }

    [Fact]
    public void Reduced_effects_disables_glow_adjustment()
    {
        var (vm, _, _) = Create();
        vm.ReducedEffects = true;
        Assert.False(vm.IsGlowAdjustable);
    }

    [Fact]
    public void Every_theme_card_reports_aa_contrast()
    {
        var (vm, _, _) = Create();
        Assert.All(vm.Themes, t => Assert.EndsWith("(AA)", t.ContrastText, StringComparison.Ordinal));
    }

    [Fact]
    public void Settings_page_hosts_the_appearance_view_model()
    {
        var shell = TestShell.Create();
        var settings = shell.Pages.Single(p => p.Key == PageKey.Settings);

        Assert.True(settings.HasBody);
        Assert.Same(shell.Appearance, settings.Body);
        // Overview, Settings, Games and My Mods are always built; the other pages need their services.
        Assert.All(shell.Pages.Where(p => p.Key is not (PageKey.Overview or PageKey.Settings or PageKey.Games or PageKey.MyMods)), p => Assert.False(p.HasBody));
    }

    [Fact]
    public void Palette_theme_command_previews_and_opens_settings()
    {
        var shell = TestShell.Create();

        shell.Palette.Query = "theme gold";
        Assert.True(shell.Palette.ExecuteSelected());

        Assert.Equal("imperial", shell.Appearance.SelectedTheme.Id);
        Assert.Equal(PageKey.Settings, shell.CurrentPage.Key);
        Assert.True(shell.Appearance.IsDirty);
    }
}

public class ThemeServiceTests
{
    private static readonly string[] RequiredBrushes =
    [
        "CanvasBrush", "SecondaryBrush", "PanelBrush", "ElevatedBrush", "AccentBrush", "AccentHoverBrush",
        "AccentTextBrush", "FocusBrush", "OnAccentBrush", "SecondaryAccentBrush", "TextPrimaryBrush",
        "TextSecondaryBrush", "TextMutedBrush", "SuccessBrush", "WarningBrush", "ErrorBrush",
        "GlassBrush", "BorderSubtleBrush", "OverlayBrush",
    ];

    public static TheoryData<string> ThemeIds => new(ThemeCatalog.All.Select(t => t.Id));

    [Theory]
    [MemberData(nameof(ThemeIds))]
    public void Dictionary_defines_every_brush_for_every_theme(string id)
    {
        var palette = ThemeCatalog.Find(id)!;
        var dict = ThemeService.BuildDictionary(palette.Derive(), AppearanceSettings.Default with { ThemeId = id });

        foreach (var key in RequiredBrushes)
        {
            var brush = Assert.IsType<SolidColorBrush>(dict[key]);
            Assert.True(brush.IsFrozen, key);
        }

        var accent = (SolidColorBrush)dict["AccentBrush"];
        Assert.Equal(palette.Accent.ToHex(), $"#{accent.Color.R:X2}{accent.Color.G:X2}{accent.Color.B:X2}");
    }

    [Fact]
    public void Glow_follows_intensity_and_is_removed_by_reduced_effects()
    {
        var tokens = ThemeCatalog.Default.Derive();

        var low = Assert.IsType<DropShadowEffect>(ThemeService.BuildDictionary(tokens, new AppearanceSettings("cyan", 10, false))["AccentGlowEffect"]);
        var high = Assert.IsType<DropShadowEffect>(ThemeService.BuildDictionary(tokens, new AppearanceSettings("cyan", 90, false))["AccentGlowEffect"]);
        Assert.True(high.BlurRadius > low.BlurRadius);
        Assert.True(high.Opacity > low.Opacity);

        Assert.Null(ThemeService.BuildDictionary(tokens, new AppearanceSettings("cyan", 90, true))["AccentGlowEffect"]);
        Assert.Null(ThemeService.BuildDictionary(tokens, new AppearanceSettings("cyan", 0, false))["AccentGlowEffect"]);
    }

    [Fact]
    public void Reduced_effects_makes_glass_opaque()
    {
        var tokens = ThemeCatalog.Default.Derive();

        var glass = (SolidColorBrush)ThemeService.BuildDictionary(tokens, AppearanceSettings.Default)["GlassBrush"];
        var opaque = (SolidColorBrush)ThemeService.BuildDictionary(tokens, AppearanceSettings.Default with { ReducedEffects = true })["GlassBrush"];

        Assert.True(glass.Opacity < 1.0);
        Assert.Equal(1.0, opaque.Opacity);
    }

    [Fact]
    public void Apply_swaps_a_single_palette_dictionary_in_place()
    {
        var resources = new System.Windows.ResourceDictionary();
        var shared = new System.Windows.ResourceDictionary();
        resources.MergedDictionaries.Add(shared);
        var service = new ThemeService(resources);

        service.Apply(AppearanceSettings.Default);
        service.Apply(AppearanceSettings.Default with { ThemeId = "neon" });
        service.Apply(AppearanceSettings.Default with { ThemeId = "crimson" });

        Assert.Equal(2, resources.MergedDictionaries.Count);
        Assert.Same(shared, resources.MergedDictionaries[1]);
        var accent = (SolidColorBrush)resources["AccentBrush"];
        Assert.Equal(Color.FromRgb(0xD6, 0x28, 0x39), accent.Color);
        Assert.Equal("crimson", service.Current!.ThemeId);
    }
}
