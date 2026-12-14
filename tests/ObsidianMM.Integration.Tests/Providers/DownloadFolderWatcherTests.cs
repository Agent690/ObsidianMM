using System.Text;
using ObsidianMM.Infrastructure.Downloads;
using ObsidianMM.Infrastructure.Storage;
using ObsidianMM.Integration.Tests.Storage;

namespace ObsidianMM.Integration.Tests.Providers;

/// <summary>Phase 13: watched download folders (stability, partial files, dedupe, bounded rescans, no changes to user files).</summary>
public sealed class DownloadFolderWatcherTests : StorageFixture
{
    private readonly SqliteWatchedFolderStore _store;
    private readonly FileContentLibrary _library;
    private readonly string _downloads;

    public DownloadFolderWatcherTests()
    {
        var db = CreateDatabase();
        db.Migrate();
        _store = new SqliteWatchedFolderStore(db);
        _library = new FileContentLibrary(Paths);
        _downloads = Path.Combine(Root, "Downloads");
        Directory.CreateDirectory(_downloads);
        _store.AddFolder(_downloads);
    }

    private DownloadFolderWatcher Watcher() => new(_store, _library, Paths, minimumAge: TimeSpan.Zero);

    private string Write(string name, string content, bool old = true)
    {
        var path = Path.Combine(_downloads, name);
        File.WriteAllText(path, content);
        if (old)
        {
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddMinutes(-5));
        }

        return path;
    }

    [Fact]
    public async Task Finished_archive_is_taken_on_the_second_scan_and_left_in_place()
    {
        var path = Write("Cloak.zip", "PK cloak");
        using var watcher = Watcher();

        var first = await watcher.ReconcileAsync();
        var second = await watcher.ReconcileAsync();

        Assert.Equal(0, first.Imported);
        Assert.Equal(1, first.Unstable);
        Assert.Equal(1, second.Imported);
        var found = Assert.Single(_store.ListFound(10));
        Assert.Equal("Cloak.zip", found.FileName);
        Assert.Equal("PK cloak", File.ReadAllText(path)); // the user's file is untouched
        Assert.Equal("PK cloak", File.ReadAllText(watcher.LibraryPathFor(found)!));
    }

    [Fact]
    public async Task File_still_growing_is_not_taken()
    {
        var path = Write("Big.7z", "part one");
        using var watcher = Watcher();
        await watcher.ReconcileAsync();

        File.AppendAllText(path, " part two");
        File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddMinutes(-4));
        var second = await watcher.ReconcileAsync();

        Assert.Equal(0, second.Imported);
        Assert.Equal(1, (await watcher.ReconcileAsync()).Imported);
    }

    [Fact]
    public async Task File_open_for_writing_is_not_taken()
    {
        var path = Write("Locked.rar", "rar");
        using var watcher = Watcher();
        await watcher.ReconcileAsync();

        using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.Read))
        {
            Assert.Equal(0, (await watcher.ReconcileAsync()).Imported);
        }

        Assert.Equal(1, (await watcher.ReconcileAsync()).Imported);
    }

    [Fact]
    public async Task Too_new_files_wait_for_the_minimum_age()
    {
        Write("Fresh.zip", "fresh", old: false);
        using var watcher = new DownloadFolderWatcher(_store, _library, Paths, minimumAge: TimeSpan.FromHours(1));

        await watcher.ReconcileAsync();

        Assert.Equal(0, (await watcher.ReconcileAsync()).Imported);
    }

    [Theory]
    [InlineData("Cloak.zip.crdownload")]
    [InlineData("Cloak.zip.part")]
    [InlineData("Cloak.7z.partial")]
    [InlineData("Cloak.zip.download")]
    [InlineData("~Cloak.zip")]
    [InlineData(".Cloak.zip")]
    [InlineData("Cloak.exe")]
    [InlineData("readme.txt")]
    public async Task Partial_and_non_archive_files_are_ignored(string name)
    {
        Write(name, "x");
        using var watcher = Watcher();

        await watcher.ReconcileAsync();
        var second = await watcher.ReconcileAsync();

        Assert.Equal(0, second.Imported);
        Assert.Empty(_store.ListFound(10));
    }

    [Fact]
    public async Task Same_content_under_two_names_is_recorded_once()
    {
        Write("Cloak.zip", "same bytes");
        Write("Cloak (1).zip", "same bytes");
        using var watcher = Watcher();

        await watcher.ReconcileAsync();
        var second = await watcher.ReconcileAsync();

        Assert.Equal(1, second.Imported);
        Assert.Equal(1, second.Duplicates);
        Assert.Single(_store.ListFound(10));
    }

    [Fact]
    public async Task Unchanged_files_are_not_hashed_again()
    {
        Write("Cloak.zip", "PK");
        using var watcher = Watcher();
        await watcher.ReconcileAsync();
        await watcher.ReconcileAsync();

        var third = await watcher.ReconcileAsync();

        Assert.Equal(0, third.Imported + third.Duplicates + third.Unstable);
    }

    [Fact]
    public async Task Scan_is_bounded_per_folder()
    {
        for (var i = 0; i < DownloadFolderWatcher.MaxEntriesPerFolder + 25; i++)
        {
            File.WriteAllText(Path.Combine(_downloads, $"note{i}.txt"), "x");
        }

        using var watcher = Watcher();
        var report = await watcher.ReconcileAsync();

        Assert.Equal(DownloadFolderWatcher.MaxEntriesPerFolder, report.Scanned);
    }

    [Fact]
    public async Task Dismissed_archives_are_hidden_and_folders_can_be_removed()
    {
        Write("Cloak.zip", "PK");
        using var watcher = Watcher();
        await watcher.ReconcileAsync();
        await watcher.ReconcileAsync();

        _store.Dismiss(_store.ListFound(10)[0].Id);
        Assert.Empty(_store.ListFound(10));

        _store.RemoveFolder(_store.ListFolders()[0].Id);
        Write("Other.zip", "other");
        await watcher.ReconcileAsync();
        Assert.Equal(0, (await watcher.ReconcileAsync()).Scanned);
    }

    [Fact]
    public void Folders_are_deduplicated_and_limited()
    {
        Assert.Single(new[] { _store.AddFolder(_downloads + Path.DirectorySeparatorChar), _store.AddFolder(_downloads.ToUpperInvariant()) }.Select(f => f.Id).Distinct());

        for (var i = 1; i < SqliteWatchedFolderStore.MaxFolders; i++)
        {
            _store.AddFolder(Path.Combine(Root, "f" + i));
        }

        Assert.Throws<InvalidOperationException>(() => _store.AddFolder(Path.Combine(Root, "one-too-many")));
    }

    [Fact]
    public async Task Watcher_events_trigger_a_scan()
    {
        using var watcher = Watcher();
        var found = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        watcher.Found += (_, _) => found.TrySetResult(true);
        watcher.Start(TimeSpan.FromMilliseconds(100));

        var path = Path.Combine(_downloads, "Live.zip");
        await File.WriteAllBytesAsync(path, Encoding.UTF8.GetBytes("PK live"));

        var done = await Task.WhenAny(found.Task, Task.Delay(TimeSpan.FromSeconds(10)));
        Assert.Same(found.Task, done);
    }

    [Fact]
    public async Task An_archive_dated_in_the_future_is_taken_once_it_has_stayed_unchanged()
    {
        // BUG-047: a file copied from a PC with a wrong clock can carry a future modified time. Its age was measured
        // from that time, so it never counted as finished, was never taken and kept the folder rescanning every tick.
        var clock = new ManualClock(DateTimeOffset.UtcNow);
        using var watcher = new DownloadFolderWatcher(_store, _library, Paths, clock, TimeSpan.FromSeconds(3));
        var path = Write("Skewed.zip", "PK skewed", old: false);
        File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddDays(1));

        var first = await watcher.ReconcileAsync();
        clock.Now += TimeSpan.FromSeconds(5);
        var second = await watcher.ReconcileAsync();

        Assert.Equal(1, first.Unstable);
        Assert.Equal(1, second.Imported);
        Assert.Equal("Skewed.zip", Assert.Single(_store.ListFound(10)).FileName);
    }

    [Fact]
    public async Task A_new_archive_still_waits_the_minimum_age_from_when_it_was_first_seen()
    {
        var clock = new ManualClock(DateTimeOffset.UtcNow);
        using var watcher = new DownloadFolderWatcher(_store, _library, Paths, clock, TimeSpan.FromSeconds(3));
        var path = Write("Skewed.zip", "PK skewed", old: false);
        File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddDays(1));

        await watcher.ReconcileAsync();
        clock.Now += TimeSpan.FromSeconds(1);

        Assert.Equal(0, (await watcher.ReconcileAsync()).Imported);
    }

    [Fact]
    public async Task Folders_are_rescanned_periodically_even_without_events()
    {
        var clock = new ManualClock(DateTimeOffset.UtcNow);
        using var watcher = new DownloadFolderWatcher(_store, _library, Paths, clock, TimeSpan.Zero);
        await watcher.ReconcileAsync(); // nothing yet; marks the time of the last scan
        Write("Late.zip", "PK late");

        clock.Now += TimeSpan.FromSeconds(10);
        await watcher.TickAsync(); // no event and too soon: no scan
        clock.Now += DownloadFolderWatcher.FullRescanInterval;
        await watcher.TickAsync(); // periodic scan: first sighting
        clock.Now += DownloadFolderWatcher.FullRescanInterval;
        await watcher.TickAsync(); // still dirty from the unstable file: second sighting, imported

        Assert.Single(_store.ListFound(10));
    }

    private sealed class ManualClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
