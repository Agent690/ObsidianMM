using System.IO;
using System.Windows;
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
    public void Offers_all_catalog_themes()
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
    public void Reset_previews_non_theme_defaults_without_saving()
    {
        var (vm, store, applier) = Create(new AppearanceSettings("celestial", 90, true));

        vm.ResetCommand.Execute(null);

        var expected = AppearanceSettings.Default with { ThemeId = "celestial" };
        Assert.Equal(expected, vm.PreviewSettings);
        Assert.Equal(expected, applier.Current);
        Assert.True(vm.IsDirty);
        Assert.Equal(0, store.SaveCount);
    }

    [Fact]
    public void Interface_size_previews_live_and_is_saved_on_apply()
    {
        var (vm, store, applier) = Create();
        Assert.Equal(AppearanceSettings.DefaultUiScale, vm.UiScale);

        vm.UiScale = 130;

        Assert.Equal(130, applier.Current!.UiScale);
        Assert.True(vm.IsDirty);
        Assert.Equal("130%", vm.UiScaleText);
        Assert.Equal(0, store.SaveCount);

        vm.ApplyCommand.Execute(null);

        Assert.Equal(130, store.Stored.UiScale);
        Assert.False(vm.IsDirty);
    }

    [Fact]
    public void Compact_spacing_previews_live_is_saved_on_apply_and_restored_by_cancel()
    {
        var (vm, store, applier) = Create();
        Assert.False(vm.Compact);

        vm.Compact = true;

        Assert.True(applier.Current!.Compact);
        Assert.True(vm.IsDirty);
        vm.CancelCommand.Execute(null);
        Assert.False(vm.Compact);
        Assert.False(applier.Current!.Compact);

        vm.Compact = true;
        vm.ApplyCommand.Execute(null);
        Assert.True(store.Stored.Compact);
    }

    [Fact]
    public void Display_detail_changes_visible_options_and_requires_apply_to_save()
    {
        var (vm, store, applier) = Create(AppearanceSettings.Default with { GlowIntensity = 70 });
        Assert.Equal(AppearanceDetail.Expert, vm.DisplayDetail);
        Assert.True(vm.ShowGlowAdjustment);
        Assert.True(vm.ShowThemeContrast);

        vm.DisplayDetail = AppearanceDetail.Simple;
        Assert.False(vm.ShowGlowAdjustment);
        Assert.False(vm.ShowThemeContrast);
        Assert.Equal(70, vm.GlowIntensity);
        Assert.Equal(70, applier.Current!.GlowIntensity);
        Assert.True(vm.IsDirty);
        Assert.Equal(0, store.SaveCount);

        vm.SelectedSettingsSection = SettingsSection.Safety;
        Assert.True(vm.ShowSafetySection);
        vm.SelectedSettingsSection = SettingsSection.Appearance;
        Assert.True(vm.IsDirty);
        vm.CancelCommand.Execute(null);
        Assert.Equal(AppearanceDetail.Expert, vm.DisplayDetail);

        vm.DisplayDetail = AppearanceDetail.Advanced;
        Assert.True(vm.ShowGlowAdjustment);
        Assert.False(vm.ShowThemeContrast);
        vm.ApplyCommand.Execute(null);
        Assert.Equal(AppearanceDetail.Advanced, store.Stored.DisplayDetail);
        Assert.Equal(70, store.Stored.GlowIntensity);
        Assert.False(vm.IsDirty);
        vm.ResetCommand.Execute(null);
        Assert.Equal(AppearanceDetail.Expert, vm.DisplayDetail);
        Assert.Equal(AppearanceDetail.Advanced, store.Stored.DisplayDetail);
    }

    [Fact]
    public void Interface_size_is_kept_in_range_and_restored_by_cancel()
    {
        var (vm, _, applier) = Create(AppearanceSettings.Default with { UiScale = 125 });
        Assert.Equal(125, vm.UiScale);

        vm.UiScale = 900;
        Assert.Equal(AppearanceSettings.MaxUiScale, vm.UiScale);
        vm.UiScale = 10;
        Assert.Equal(AppearanceSettings.MinUiScale, vm.UiScale);

        vm.CancelCommand.Execute(null);

        Assert.Equal(125, vm.UiScale);
        Assert.Equal(125, applier.Current!.UiScale);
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
    public void Palette_has_no_theme_selection_but_navigation_still_works()
    {
        var shell = TestShell.Create();
        var original = shell.Appearance.SelectedTheme.Id;

        Assert.DoesNotContain(shell.Palette.Results, command => command.Category == "Theme");
        shell.Palette.Query = "theme gold";
        Assert.False(shell.Palette.ExecuteSelected());
        Assert.Equal(original, shell.Appearance.SelectedTheme.Id);
        Assert.False(shell.Appearance.IsDirty);

        shell.Palette.Query = "go to settings";
        Assert.True(shell.Palette.ExecuteSelected());
        Assert.Equal(PageKey.Settings, shell.CurrentPage.Key);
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

    [Theory]
    [MemberData(nameof(ThemeIds))]
    public void Rendered_brushes_meet_text_and_focus_contrast_in_both_effect_modes(string id)
    {
        var tokens = ThemeCatalog.Find(id)!.Derive();
        foreach (var reduced in new[] { false, true })
        {
            var dict = ThemeService.BuildDictionary(tokens, AppearanceSettings.Default with { ThemeId = id, ReducedEffects = reduced });
            ColorRgb GetColor(string key)
            {
                var brush = Assert.IsType<SolidColorBrush>(dict[key + "Brush"]);
                return new ColorRgb(brush.Color.R, brush.Color.G, brush.Color.B);
            }

            var surfaces = new[] { "Canvas", "Secondary", "Panel", "Elevated", "Glass" };
            var text = new[] { "TextPrimary", "TextSecondary", "TextMuted", "AccentText", "Success", "Warning", "Error" };
            foreach (var surface in surfaces)
            {
                foreach (var foreground in text)
                {
                    var ratio = ColorRgb.ContrastRatio(GetColor(foreground), GetColor(surface));
                    Assert.True(ratio >= ThemePalette.MinimumTextContrast, $"{id}: {foreground} on {surface} is {ratio:0.00}:1");
                }

                var focus = ColorRgb.ContrastRatio(GetColor("Focus"), GetColor(surface));
                Assert.True(focus >= ThemePalette.MinimumUiContrast, $"{id}: Focus on {surface} is {focus:0.00}:1");
            }

            foreach (var fill in new[] { "PrimaryAction", "PrimaryActionHover" })
            {
                var contrast = ColorRgb.ContrastRatio(GetColor("OnPrimaryAction"), GetColor(fill));
                Assert.True(contrast >= ThemePalette.MinimumTextContrast, $"{id}: Primary label on {fill} is {contrast:0.00}:1");
            }
        }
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

    [Theory]
    [MemberData(nameof(ThemeIds))]
    public void Panels_and_overlays_are_opaque_so_text_on_them_stays_sharp(string id)
    {
        var tokens = ThemeCatalog.Find(id)!.Derive();

        foreach (var reduced in new[] { false, true })
        {
            var dict = ThemeService.BuildDictionary(tokens, AppearanceSettings.Default with { ThemeId = id, ReducedEffects = reduced });
            foreach (var key in new[] { "GlassBrush", "OverlayBrush" })
            {
                var brush = (SolidColorBrush)dict[key];
                Assert.True(brush.Opacity == 1.0 && brush.Color.A == 255, $"{id} {key} reduced={reduced} is see-through");
            }
        }
    }

    [Fact]
    public void Glass_keeps_its_look_as_a_solid_mix_of_panel_and_canvas()
    {
        var tokens = ThemeCatalog.Default.Derive();

        var glass = ((SolidColorBrush)ThemeService.BuildDictionary(tokens, AppearanceSettings.Default)["GlassBrush"]).Color;
        var solid = ((SolidColorBrush)ThemeService.BuildDictionary(tokens, AppearanceSettings.Default with { ReducedEffects = true })["GlassBrush"]).Color;

        // Effects on: 80 % panel over the canvas, as the translucent brush used to look. Reduced effects: the plain panel.
        Assert.Equal(Mix(tokens.Panel.R, tokens.Canvas.R), glass.R);
        Assert.Equal(Mix(tokens.Panel.G, tokens.Canvas.G), glass.G);
        Assert.Equal(Mix(tokens.Panel.B, tokens.Canvas.B), glass.B);
        Assert.Equal(Color.FromRgb(tokens.Panel.R, tokens.Panel.G, tokens.Panel.B), solid);

        static byte Mix(byte panel, byte canvas) => (byte)Math.Round((panel * 0.8) + (canvas * 0.2), MidpointRounding.AwayFromZero);
    }

    [Fact]
    public void Glow_stays_a_thin_halo_even_at_full_strength()
    {
        var tokens = ThemeCatalog.Default.Derive();

        var full = Assert.IsType<DropShadowEffect>(ThemeService.BuildDictionary(tokens, new AppearanceSettings("cyan", 100, false))["AccentGlowEffect"]);
        var standard = Assert.IsType<DropShadowEffect>(ThemeService.BuildDictionary(tokens, AppearanceSettings.Default)["AccentGlowEffect"]);

        Assert.True(full.BlurRadius <= 10, $"BlurRadius {full.BlurRadius}");
        Assert.True(full.Opacity <= 0.45, $"Opacity {full.Opacity}");
        Assert.True(standard.BlurRadius <= 6, $"BlurRadius {standard.BlurRadius}");
    }

    [Theory]
    [InlineData(false, 16, 12, 6, 10, 8, 3)]
    [InlineData(true, 10, 10, 3, 8, 4, 1)]
    public void Density_sets_the_spacing_of_panels_buttons_and_list_rows(bool compact, double panel, double buttonX, double buttonY,
        double rowX, double rowY, double rowGap)
    {
        var dict = ThemeService.BuildDictionary(ThemeCatalog.Default.Derive(), AppearanceSettings.Default with { Compact = compact });

        Assert.Equal(new Thickness(panel), dict["PanelPadding"]);
        Assert.Equal(new Thickness(buttonX, buttonY, buttonX, buttonY), dict["ButtonPadding"]);
        Assert.Equal(new Thickness(rowX, rowY, rowX, rowY), dict["RowPadding"]);
        Assert.Equal(new Thickness(0, rowGap, 0, rowGap), dict["RowMargin"]);
        Assert.IsType<Thickness>(dict["NavItemPadding"]);
    }

    [Theory]
    [InlineData(100, 1.0, TextFormattingMode.Display)]
    [InlineData(115, 1.15, TextFormattingMode.Ideal)]
    [InlineData(150, 1.5, TextFormattingMode.Ideal)]
    public void Interface_size_scales_the_window_and_picks_text_formatting(int percent, double factor, TextFormattingMode mode)
    {
        var dict = ThemeService.BuildDictionary(ThemeCatalog.Default.Derive(), AppearanceSettings.Default with { UiScale = percent });

        var transform = Assert.IsType<ScaleTransform>(dict["UiScaleTransform"]);
        Assert.Equal(factor, transform.ScaleX, 3);
        Assert.Equal(factor, transform.ScaleY, 3);
        Assert.True(transform.IsFrozen);
        Assert.Equal(mode, Assert.IsType<TextFormattingMode>(dict["UiTextFormattingMode"]));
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
