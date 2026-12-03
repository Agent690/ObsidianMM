using ObsidianMM.Core.Appearance;
using ObsidianMM.Infrastructure.Settings;

namespace ObsidianMM.Integration.Tests;

/// <summary>Runs only against a fresh temporary directory (AGENTS.md: fixture directories only).</summary>
public sealed class JsonAppearanceSettingsStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "ObsidianMM.Tests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Fact]
    public void Missing_file_returns_defaults_without_creating_anything()
    {
        var store = new JsonAppearanceSettingsStore(_dir);

        Assert.Equal(AppearanceSettings.Default, store.Load());
        Assert.Null(store.LastLoadProblem);
        Assert.False(Directory.Exists(_dir));
    }

    [Fact]
    public void Save_then_load_round_trips()
    {
        var store = new JsonAppearanceSettingsStore(_dir);
        var settings = new AppearanceSettings("imperial", 75, true);

        store.Save(settings);

        Assert.Equal(settings, new JsonAppearanceSettingsStore(_dir).Load());
    }

    [Fact]
    public void Save_leaves_no_temporary_files()
    {
        var store = new JsonAppearanceSettingsStore(_dir);
        store.Save(new AppearanceSettings("neon", 10, false));
        store.Save(new AppearanceSettings("crimson", 20, false));

        Assert.Equal(new[] { JsonAppearanceSettingsStore.FileName }, Directory.GetFiles(_dir).Select(Path.GetFileName));
    }

    [Fact]
    public void Save_normalizes_values()
    {
        var store = new JsonAppearanceSettingsStore(_dir);
        store.Save(new AppearanceSettings("nope", 999, false));

        Assert.Equal(new AppearanceSettings("cyan", 100, false), store.Load());
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("null")]
    [InlineData("[1,2,3]")]
    public void Corrupt_file_falls_back_to_defaults_and_is_not_overwritten(string content)
    {
        Directory.CreateDirectory(_dir);
        var path = Path.Combine(_dir, JsonAppearanceSettingsStore.FileName);
        File.WriteAllText(path, content);
        var store = new JsonAppearanceSettingsStore(_dir);

        Assert.Equal(AppearanceSettings.Default, store.Load());
        Assert.NotNull(store.LastLoadProblem);
        Assert.Equal(content, File.ReadAllText(path));
    }

    [Fact]
    public void Oversized_file_is_not_parsed()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(Path.Combine(_dir, JsonAppearanceSettingsStore.FileName), new string(' ', 70 * 1024) + "{}");
        var store = new JsonAppearanceSettingsStore(_dir);

        Assert.Equal(AppearanceSettings.Default, store.Load());
        Assert.Contains("too large", store.LastLoadProblem, StringComparison.Ordinal);
    }

    [Fact]
    public void Missing_fields_use_defaults_and_unknown_fields_are_ignored()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(Path.Combine(_dir, JsonAppearanceSettingsStore.FileName),
            """{ "themeId": "titanium", "futureSetting": true }""");

        var loaded = new JsonAppearanceSettingsStore(_dir).Load();

        Assert.Equal(new AppearanceSettings("titanium", AppearanceSettings.DefaultGlow, false), loaded);
    }

    [Fact]
    public void Interface_size_is_saved_and_loaded()
    {
        var store = new JsonAppearanceSettingsStore(_dir);

        store.Save(new AppearanceSettings("cyan", 20, false, 135));

        Assert.Equal(135, new JsonAppearanceSettingsStore(_dir).Load().UiScale);
        Assert.Contains("\"uiScale\": 135", File.ReadAllText(store.FilePath), StringComparison.Ordinal);
    }

    [Fact]
    public void A_file_saved_before_the_size_setting_existed_gets_the_larger_default()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(Path.Combine(_dir, JsonAppearanceSettingsStore.FileName),
            """{ "schemaVersion": 1, "themeId": "neon", "glowIntensity": 40, "reducedEffects": false }""");

        var loaded = new JsonAppearanceSettingsStore(_dir).Load();

        Assert.Equal(AppearanceSettings.DefaultUiScale, loaded.UiScale);
        Assert.Equal(115, loaded.UiScale);
    }

    [Fact]
    public void An_out_of_range_interface_size_is_clamped_on_load()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(Path.Combine(_dir, JsonAppearanceSettingsStore.FileName),
            """{ "themeId": "neon", "uiScale": 900 }""");

        Assert.Equal(150, new JsonAppearanceSettingsStore(_dir).Load().UiScale);
    }

    [Fact]
    public void Compact_spacing_is_saved_and_loaded_and_old_files_stay_comfortable()
    {
        var store = new JsonAppearanceSettingsStore(_dir);

        store.Save(AppearanceSettings.Default with { Compact = true });

        Assert.True(new JsonAppearanceSettingsStore(_dir).Load().Compact);
        Assert.Contains("\"compact\": true", File.ReadAllText(store.FilePath), StringComparison.Ordinal);

        File.WriteAllText(store.FilePath, """{ "schemaVersion": 1, "themeId": "neon", "glowIntensity": 40 }""");
        Assert.False(new JsonAppearanceSettingsStore(_dir).Load().Compact);
    }

    [Fact]
    public void Interface_detail_round_trips_as_a_named_preference()
    {
        var store = new JsonAppearanceSettingsStore(_dir);
        store.Save(AppearanceSettings.Default with { DisplayDetail = AppearanceDetail.Advanced });

        Assert.Equal(AppearanceDetail.Advanced, store.Load().DisplayDetail);
        Assert.Contains("\"displayDetail\": \"Advanced\"", File.ReadAllText(store.FilePath), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("""{ "themeId": "imperial", "uiScale": 130 }""")]
    [InlineData("""{ "themeId": "imperial", "uiScale": 130, "displayDetail": "future" }""")]
    [InlineData("""{ "themeId": "imperial", "uiScale": 130, "displayDetail": "900" }""")]
    public void Legacy_or_unknown_detail_keeps_existing_options_and_saved_appearance(string json)
    {
        var store = new JsonAppearanceSettingsStore(_dir);
        Directory.CreateDirectory(_dir);
        File.WriteAllText(store.FilePath, json);

        var settings = store.Load();
        Assert.Equal(AppearanceDetail.Expert, settings.DisplayDetail);
        Assert.Equal("imperial", settings.ThemeId);
        Assert.Equal(130, settings.UiScale);
    }

    [Fact]
    public void Relative_directory_is_rejected() =>
        Assert.Throws<ArgumentException>(() => new JsonAppearanceSettingsStore("relative\\path"));
}
