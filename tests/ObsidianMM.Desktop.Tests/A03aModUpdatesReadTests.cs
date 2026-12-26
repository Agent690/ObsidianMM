using ObsidianMM.Core.Updates;
using ObsidianMM.Desktop.Updates;

namespace ObsidianMM.Desktop.Tests;

/// <summary>
/// A03a (design review V2, sections 3 and 7): reading compatibility for the My Mods badge must not change the
/// stored evidence. The store here is an in-memory stand-in that follows the A03a SqliteUpdateStore rules
/// (the note with the highest row id per version wins; InvalidateOtherBuilds changes nothing for an unknown current
/// build and only marks notes made on another known build). No database, game or user state is touched.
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

    [Fact]
    public void A03a_observing_build_B_then_A_leaves_the_owners_note_for_A_historical()
    {
        var store = new MemoryCompatibilityStore();
        var updates = Updates(store);
        updates.RecordWorks(Version, InstallationId, "fp-A");

        updates.ObserveBuild(InstallationId, "fp-B");
        updates.ObserveBuild(InstallationId, "fp-A");

        var latest = Assert.Single(updates.Compatibility(InstallationId, "fp-A"), r => r.ModVersionId == Version);
        Assert.Equal("fp-A", latest.GameBuild);
        Assert.True(latest.Invalidated);
        Assert.Equal(CompatibilityStanding.Earlier, CompatibilityEvidence.Classify(latest, "fp-A"));
        Assert.NotEqual(CompatibilityStanding.Confirmed, CompatibilityEvidence.Classify(latest, "fp-A"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void A03a_observing_an_unknown_build_changes_no_note(string? observed)
    {
        var store = new MemoryCompatibilityStore();
        var updates = Updates(store);
        updates.RecordWorks(Version, InstallationId, "fp-A");

        updates.ObserveBuild(InstallationId, observed);

        var latest = Assert.Single(store.ListLatest(InstallationId), r => r.ModVersionId == Version);
        Assert.False(latest.Invalidated);
        Assert.Equal(0, store.InvalidatedCount);
        Assert.Equal(CompatibilityStanding.Confirmed, CompatibilityEvidence.Classify(latest, "fp-A"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void A03a_an_owner_note_with_an_unknown_stored_build_is_never_invalidated_or_shown_as_earlier(string? storedBuild)
    {
        var store = new MemoryCompatibilityStore();
        var updates = Updates(store);
        store.Record(Version, InstallationId, storedBuild, CompatibilityState.Tested, CompatibilityEvidence.OwnerSource);

        updates.ObserveBuild(InstallationId, "fp-B");

        var latest = Assert.Single(updates.Compatibility(InstallationId, "fp-B"), r => r.ModVersionId == Version);
        Assert.False(latest.Invalidated);
        Assert.Equal(0, store.InvalidatedCount);
        Assert.Equal(CompatibilityStanding.None, CompatibilityEvidence.Classify(latest, "fp-B"));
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
            if (!CompatibilityEvidence.IsKnownBuild(currentBuild))
            {
                return 0;
            }

            var changed = 0;
            foreach (var row in _rows.Where(r => r.InstallationId == installationId && !r.Invalidated))
            {
                if (CompatibilityEvidence.IsKnownBuild(row.GameBuild) && !string.Equals(row.GameBuild, currentBuild, StringComparison.Ordinal))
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
