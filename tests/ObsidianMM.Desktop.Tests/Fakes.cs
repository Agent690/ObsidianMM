using ObsidianMM.Core.Appearance;
using ObsidianMM.Core.Games;
using ObsidianMM.Games;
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

internal sealed class InMemoryGameRepository : IGameRepository
{
    private readonly List<KnownInstallation> _items = [];

    public List<GameCandidate> Recorded { get; } = [];

    public IReadOnlyList<KnownInstallation> ListInstallations() => _items.ToList();

    public KnownInstallation AddInstallation(GameProfile profile, string rootPath, DetectionSource source, string? buildId)
    {
        if (_items.Any(i => string.Equals(i.RootPath, rootPath, StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException("This game folder is already added.");
        }

        var item = new KnownInstallation(_items.Count + 1, profile.AdapterId, rootPath, source, buildId);
        _items.Add(item);
        return item;
    }

    public void UpdateRoot(long installationId, string newRootPath)
    {
        var index = _items.FindIndex(i => i.Id == installationId);
        _items[index] = _items[index] with { RootPath = newRootPath };
    }

    public void RecordCandidates(IEnumerable<GameCandidate> candidates) => Recorded.AddRange(candidates);
}

internal sealed class FakeFolderPicker(string? result = null) : IFolderPicker
{
    public string? Result { get; set; } = result;

    public string? PickFolder(string title) => Result;
}

internal static class TestShell
{
    public static GamesViewModel CreateGames(IGameRepository? repository = null, GameScanner? scanner = null, IFolderPicker? picker = null) =>
        new(repository ?? new InMemoryGameRepository(), scanner ?? new GameScanner([]), picker ?? new FakeFolderPicker());

    public static ShellViewModel Create(GamesViewModel? games = null) =>
        new(new TaskCenterViewModel(), new AppearanceViewModel(new FakeSettingsStore(), new FakeThemeApplier()), games ?? CreateGames());
}
