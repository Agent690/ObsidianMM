using ObsidianMM.Core.Appearance;
using ObsidianMM.Desktop.Themes;
using ObsidianMM.Desktop.ViewModels;

namespace ObsidianMM.Desktop.Tests;

internal sealed class FakeSettingsStore(AppearanceSettings? initial = null) : IAppearanceSettingsStore
{
    public AppearanceSettings Stored { get; private set; } = initial ?? AppearanceSettings.Default;

    public int SaveCount { get; private set; }

    public Exception? FailWith { get; set; }

    public AppearanceSettings Load() => Stored;

    public void Save(AppearanceSettings settings)
    {
        if (FailWith is not null)
        {
            throw FailWith;
        }

        Stored = settings;
        SaveCount++;
    }
}

internal sealed class FakeThemeApplier : IThemeApplier
{
    public List<AppearanceSettings> Applied { get; } = [];

    public AppearanceSettings? Current => Applied.Count == 0 ? null : Applied[^1];

    public void Apply(AppearanceSettings settings) => Applied.Add(settings);
}

internal static class TestShell
{
    public static ShellViewModel Create() =>
        new(new TaskCenterViewModel(), new AppearanceViewModel(new FakeSettingsStore(), new FakeThemeApplier()));
}
