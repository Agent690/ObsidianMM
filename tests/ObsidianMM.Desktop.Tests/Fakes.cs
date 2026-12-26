using ObsidianMM.Application.Mods;
using ObsidianMM.Core.Appearance;
using ObsidianMM.Core.Archives;
using ObsidianMM.Core.Games;
using ObsidianMM.Desktop.Themes;
using ObsidianMM.Desktop.ViewModels;
using ObsidianMM.Games;
using ObsidianMM.Games.Classification;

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

internal sealed class FakeStager : IArchiveStager
{
    public Func<string, StagingResult>? OnStage { get; set; }

    public List<StagingResult> Discarded { get; } = [];

    public System.Collections.Concurrent.ConcurrentQueue<string> Staged { get; } = new();

    public Task<StagingResult> StageAsync(string sourcePath, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Staged.Enqueue(sourcePath);
        return Task.FromResult(OnStage?.Invoke(sourcePath)
            ?? new StagingResult("id", "C:\\staging\\id", ArchiveFormat.Zip, [], [], ScanReport.NotChecked("test")));
    }

    public void Discard(StagingResult staging) => Discarded.Add(staging);

    public int ReconcileAbandoned() => 0;
}

internal sealed class NoActiveGame : IActiveGame
{
    public KnownInstallation? ActiveInstallation => null;

    public event EventHandler? ActiveGameChanged
    {
        add { }
        remove { }
    }
}

/// <summary>The game in use for page tests; <see cref="Switch"/> chooses another game the way the Games page does.</summary>
internal sealed class TestActiveGame(KnownInstallation? installation) : IActiveGame
{
    public KnownInstallation? ActiveInstallation { get; private set; } = installation;

    public event EventHandler? ActiveGameChanged;

    public void Switch(KnownInstallation? next)
    {
        ActiveInstallation = next;
        ActiveGameChanged?.Invoke(this, EventArgs.Empty);
    }
}

internal sealed class FakeFilePicker(string? result = null) : IFilePicker
{
    public string? PickFile(string title, string filter) => result;
}

internal static class TestShell
{
    public static MyModsViewModel CreateMyMods(IArchiveStager? stager = null, IFilePicker? picker = null, IActiveGame? activeGame = null) =>
        new(stager ?? new FakeStager(), picker ?? new FakeFilePicker(), new ArchiveClassificationQuery(new UnrealPackageClassifier(), GameProfiles.All), activeGame ?? new NoActiveGame());

    public static GamesViewModel CreateGames(IGameRepository? repository = null, GameScanner? scanner = null, IFolderPicker? picker = null) =>
        new(repository ?? new InMemoryGameRepository(), scanner ?? new GameScanner([]), picker ?? new FakeFolderPicker());

    public static ShellViewModel Create(GamesViewModel? games = null, MyModsViewModel? myMods = null) =>
        new(new TaskCenterViewModel(), new AppearanceViewModel(new FakeSettingsStore(), new FakeThemeApplier()), games ?? CreateGames(), myMods ?? CreateMyMods());
}
