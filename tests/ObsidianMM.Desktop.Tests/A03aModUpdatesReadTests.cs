using ObsidianMM.Core.Updates;
using ObsidianMM.Desktop.Updates;

namespace ObsidianMM.Desktop.Tests;

/// <summary>
/// A03a (design review V2, sections 3 and 7): reading compatibility for the My Mods badge must not change the
/// stored evidence. The store here is an in-memory stand-in that follows the current SqliteUpdateStore rules
/// (newest note per version wins; InvalidateOtherBuilds marks every note whose build differs, or every note when
/// the build is null). No database, game or user state is touched.
/// </summary>
public sealed class A03aModUpdatesReadTests
{
    private const long InstallationId = 1;
    private const long Version = 10;

    [Fact]
    public void A03a_reading_compatibility_on_another_build_does_not_change_the_stored_note()
    {
        var store = new MemoryCompatibilityStore();
        store.Record(Version, InstallationId, "fp-1", CompatibilityState.Tested, "owner");
        var updates = Updates(store);

        var shown = updates.Compatibility(InstallationId, "fp-2");

        var record = Assert.Single(shown, r => r.ModVersionId == Version);
        Assert.Equal("fp-1", record.GameBuild);
        var stored = Assert.Single(store.ListLatest(InstallationId), r => r.ModVersionId == Version);
        Assert.False(stored.Invalidated);
    }

    [Fact]
    public void A03a_after_reads_on_build_A_then_B_then_A_the_owners_note_for_A_is_still_valid()
    {
        var store = new MemoryCompatibilityStore();
        store.Record(Version, InstallationId, "fp-1", CompatibilityState.Tested, "owner");
        var updates = Updates(store);

        updates.Compatibility(InstallationId, "fp-1");
        updates.Compatibility(InstallationId, "fp-2");
        var shown = updates.Compatibility(InstallationId, "fp-1");

        var record = Assert.Single(shown, r => r.ModVersionId == Version);
        Assert.Equal("fp-1", record.GameBuild);
        Assert.Equal(CompatibilityState.Tested, record.State);
        Assert.False(record.Invalidated);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void A03a_reading_compatibility_with_an_unknown_build_keeps_every_note(string? currentBuild)
    {
        var store = new MemoryCompatibilityStore();
        store.Record(Version, InstallationId, "fp-1", CompatibilityState.Tested, "owner");
        var updates = Updates(store);

        updates.Compatibility(InstallationId, currentBuild);

        var stored = Assert.Single(store.ListLatest(InstallationId), r => r.ModVersionId == Version);
        Assert.False(stored.Invalidated);
        Assert.Equal(0, store.InvalidatedCount);
    }

    [Fact]
    public void A03a_marking_works_and_broken_records_the_owner_as_the_source()
    {
        var store = new MemoryCompatibilityStore();
        var updates = Updates(store);

        updates.RecordWorks(Version, InstallationId, "fp-1");
        updates.RecordBroken(Version + 1, InstallationId, "fp-1");

        var latest = store.ListLatest(InstallationId);
        Assert.All(latest, r => Assert.Equal("owner", r.Source));
        Assert.Equal(CompatibilityState.Tested, Assert.Single(latest, r => r.ModVersionId == Version).State);
        Assert.Equal(CompatibilityState.Incompatible, Assert.Single(latest, r => r.ModVersionId == Version + 1).State);
    }

    private static ModUpdates Updates(ICompatibilityStore store) => new(null!, store, null!, null!, null!);

    /// <summary>Follows SqliteUpdateStore's compatibility rules in memory.</summary>
    private sealed class MemoryCompatibilityStore : ICompatibilityStore
    {
        private readonly List<Row> _rows = [];

        public int InvalidatedCount => _rows.Count(r => r.Invalidated);

        public void Record(long modVersionId, long installationId, string? gameBuild, CompatibilityState state, string source)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(source);
            _rows.Add(new Row(_rows.Count + 1, modVersionId, installationId, gameBuild, state, source, DateTimeOffset.UtcNow));
        }

        public IReadOnlyList<CompatibilityRecord> ListLatest(long installationId) =>
            _rows.Where(r => r.InstallationId == installationId)
                .GroupBy(r => r.ModVersionId)
                .Select(g => g.MaxBy(r => r.Id)!)
                .Select(r => new CompatibilityRecord(r.ModVersionId, r.GameBuild, r.State, r.Source, r.RecordedUtc, r.Invalidated))
                .ToList();

        public int InvalidateOtherBuilds(long installationId, string? currentBuild)
        {
            var changed = 0;
            foreach (var row in _rows.Where(r => r.InstallationId == installationId && !r.Invalidated))
            {
                if (row.GameBuild is null || currentBuild is null || !string.Equals(row.GameBuild, currentBuild, StringComparison.Ordinal))
                {
                    row.Invalidated = true;
                    changed++;
                }
            }

            return changed;
        }

        public IReadOnlyList<ConfirmedVersion> ListForBuild(long installationId, string gameBuild) =>
            _rows.Where(r => r.InstallationId == installationId && string.Equals(r.GameBuild, gameBuild, StringComparison.Ordinal))
                .GroupBy(r => r.ModVersionId)
                .Select(g => g.MaxBy(r => r.Id)!)
                .Select(r => new ConfirmedVersion(r.ModVersionId, "Mod " + r.ModVersionId, null, r.State))
                .ToList();

        private sealed class Row(long id, long modVersionId, long installationId, string? gameBuild, CompatibilityState state, string source, DateTimeOffset recordedUtc)
        {
            public long Id { get; } = id;

            public long ModVersionId { get; } = modVersionId;

            public long InstallationId { get; } = installationId;

            public string? GameBuild { get; } = gameBuild;

            public CompatibilityState State { get; } = state;

            public string Source { get; } = source;

            public DateTimeOffset RecordedUtc { get; } = recordedUtc;

            public bool Invalidated { get; set; }
        }
    }
}
