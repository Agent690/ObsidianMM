using ObsidianMM.Application.Mods;
using ObsidianMM.Core.Archives;
using ObsidianMM.Core.Classification;
using ObsidianMM.Core.Games;
using ObsidianMM.Games;

namespace ObsidianMM.Integration.Tests.Classification;

/// <summary>
/// A01 pilot: the archive classification query picks which game profile(s) to classify a staged archive against.
/// It must not reinterpret classifier statuses. Uses a recording fake classifier and in-memory models only.
/// </summary>
public sealed class ArchiveClassificationQueryTests
{
    private static readonly StagingResult Staging = new(
        "stage-1",
        "unused-in-tests",
        ArchiveFormat.Zip,
        [],
        [],
        ScanReport.NotChecked("test"));

    // Explicit fixture: independent of GameProfiles.All growing as games are added.
    private static readonly IReadOnlyList<GameProfile> Catalog = [GameProfiles.BlackMythWukong, GameProfiles.StellarBlade];

    private static ClassificationResult Result(string adapterId, ClassificationStatus status) => new(
        adapterId,
        PackageKind.PakMod,
        status,
        [],
        [],
        false,
        [],
        [],
        [],
        [],
        "fp-" + adapterId + "-" + status);

    [Fact]
    public void Active_id_classifies_once_against_that_profile_and_returns_its_result_without_fallback_list()
    {
        var second = Catalog[1];
        var expected = Result(second.AdapterId, ClassificationStatus.Ready);
        var classifier = new RecordingClassifier(_ => expected);
        var query = new ArchiveClassificationQuery(classifier, Catalog);

        var result = query.Evaluate(Staging, second.AdapterId);

        var call = Assert.Single(classifier.Calls);
        Assert.Same(Staging, call.Staging);
        Assert.Same(second, call.Profile);
        Assert.Same(second, result.ActiveProfile);
        Assert.Same(expected, result.Displayed);
        Assert.Empty(result.FittingProfiles);
    }

    [Theory]
    [InlineData(ClassificationStatus.Ready)]
    [InlineData(ClassificationStatus.NeedsChoice)]
    [InlineData(ClassificationStatus.Unsupported)]
    [InlineData(ClassificationStatus.Unknown)]
    public void Active_id_returns_selected_result_for_every_status_unchanged(ClassificationStatus status)
    {
        var first = Catalog[0];
        var expected = Result(first.AdapterId, status);
        var classifier = new RecordingClassifier(_ => expected);
        var query = new ArchiveClassificationQuery(classifier, Catalog);

        var result = query.Evaluate(Staging, first.AdapterId);

        Assert.Single(classifier.Calls);
        Assert.Same(first, result.ActiveProfile);
        Assert.Same(expected, result.Displayed);
        Assert.Equal(status, result.Displayed.Status);
        Assert.Empty(result.FittingProfiles);
    }

    [Fact]
    public void Null_active_id_classifies_every_profile_once_in_catalog_order()
    {
        var classifier = new RecordingClassifier(p => Result(p.AdapterId, ClassificationStatus.Unknown));
        var query = new ArchiveClassificationQuery(classifier, Catalog);

        var result = query.Evaluate(Staging, null);

        Assert.Equal(Catalog.Select(p => p.AdapterId), classifier.Calls.Select(c => c.Profile.AdapterId));
        Assert.All(classifier.Calls, c => Assert.Same(Staging, c.Staging));
        Assert.Null(result.ActiveProfile);
    }

    [Fact]
    public void Unknown_id_falls_back_to_all_profiles_in_catalog_order()
    {
        var classifier = new RecordingClassifier(p => Result(p.AdapterId, ClassificationStatus.Unknown));
        var query = new ArchiveClassificationQuery(classifier, Catalog);

        var result = query.Evaluate(Staging, "no-such-adapter");

        Assert.Equal(Catalog.Select(p => p.AdapterId), classifier.Calls.Select(c => c.Profile.AdapterId));
        Assert.Null(result.ActiveProfile);
    }

    [Fact]
    public void Case_mismatched_id_is_not_an_active_match_and_falls_back()
    {
        var first = Catalog[0];
        var mismatched = first.AdapterId.ToUpperInvariant();
        Assert.NotEqual(first.AdapterId, mismatched);
        var classifier = new RecordingClassifier(p => Result(p.AdapterId, ClassificationStatus.Unknown));
        var query = new ArchiveClassificationQuery(classifier, Catalog);

        var result = query.Evaluate(Staging, mismatched);

        Assert.Equal(Catalog.Count, classifier.Calls.Count);
        Assert.Equal(Catalog.Select(p => p.AdapterId), classifier.Calls.Select(c => c.Profile.AdapterId));
        Assert.Null(result.ActiveProfile);
    }

    [Fact]
    public void Fallback_treats_ready_and_needs_choice_as_fitting_and_excludes_unsupported_and_unknown_preserving_order()
    {
        var results = new Dictionary<string, ClassificationResult>(StringComparer.Ordinal)
        {
            [Catalog[0].AdapterId] = Result(Catalog[0].AdapterId, ClassificationStatus.NeedsChoice),
            [Catalog[1].AdapterId] = Result(Catalog[1].AdapterId, ClassificationStatus.Ready),
        };
        var classifier = new RecordingClassifier(p => results[p.AdapterId]);
        var query = new ArchiveClassificationQuery(classifier, Catalog);

        var result = query.Evaluate(Staging, null);

        Assert.Same(results[Catalog[0].AdapterId], result.Displayed);
        Assert.Equal(ClassificationStatus.NeedsChoice, result.Displayed.Status);
        Assert.Equal(new[] { Catalog[0], Catalog[1] }, result.FittingProfiles);
        Assert.Equal(2, classifier.Calls.Count);
    }

    [Theory]
    [InlineData(ClassificationStatus.Unsupported)]
    [InlineData(ClassificationStatus.Unknown)]
    public void Fallback_excludes_non_fitting_statuses_and_displays_first_result_when_none_fit(ClassificationStatus status)
    {
        var results = Catalog.ToDictionary(p => p.AdapterId, p => Result(p.AdapterId, status), StringComparer.Ordinal);
        var classifier = new RecordingClassifier(p => results[p.AdapterId]);
        var query = new ArchiveClassificationQuery(classifier, Catalog);

        var result = query.Evaluate(Staging, null);

        Assert.Empty(result.FittingProfiles);
        Assert.Same(results[Catalog[0].AdapterId], result.Displayed);
        Assert.Null(result.ActiveProfile);
        Assert.Equal(status, result.Displayed.Status);
    }

    [Fact]
    public void Fallback_displays_first_fitting_result_not_first_result()
    {
        var results = new Dictionary<string, ClassificationResult>(StringComparer.Ordinal)
        {
            [Catalog[0].AdapterId] = Result(Catalog[0].AdapterId, ClassificationStatus.Unsupported),
            [Catalog[1].AdapterId] = Result(Catalog[1].AdapterId, ClassificationStatus.NeedsChoice),
        };
        var classifier = new RecordingClassifier(p => results[p.AdapterId]);
        var query = new ArchiveClassificationQuery(classifier, Catalog);

        var result = query.Evaluate(Staging, null);

        Assert.Same(results[Catalog[1].AdapterId], result.Displayed);
        Assert.Equal(new[] { Catalog[1] }, result.FittingProfiles);
        Assert.Equal(2, classifier.Calls.Count);
    }

    [Fact]
    public void Fallback_displays_first_of_several_fitting_results()
    {
        var results = Catalog.ToDictionary(p => p.AdapterId, p => Result(p.AdapterId, ClassificationStatus.Ready), StringComparer.Ordinal);
        var classifier = new RecordingClassifier(p => results[p.AdapterId]);
        var query = new ArchiveClassificationQuery(classifier, Catalog);

        var result = query.Evaluate(Staging, null);

        Assert.Same(results[Catalog[0].AdapterId], result.Displayed);
        Assert.Equal(Catalog, result.FittingProfiles);
    }

    [Fact]
    public void Classifier_exception_propagates_for_active_id()
    {
        var failure = new InvalidOperationException("boom");
        var classifier = new RecordingClassifier(_ => throw failure);
        var query = new ArchiveClassificationQuery(classifier, Catalog);

        var thrown = Assert.Throws<InvalidOperationException>(() => query.Evaluate(Staging, Catalog[0].AdapterId));

        Assert.Same(failure, thrown);
    }

    [Fact]
    public void Classifier_exception_propagates_during_fallback_and_stops_further_calls()
    {
        var failure = new InvalidOperationException("boom");
        var classifier = new RecordingClassifier(_ => throw failure);
        var query = new ArchiveClassificationQuery(classifier, Catalog);

        var thrown = Assert.Throws<InvalidOperationException>(() => query.Evaluate(Staging, null));

        Assert.Same(failure, thrown);
        Assert.Single(classifier.Calls);
        Assert.Same(Catalog[0], classifier.Calls[0].Profile);
    }

    [Fact]
    public void Constructor_rejects_null_classifier()
    {
        var ex = Assert.Throws<ArgumentNullException>(() => new ArchiveClassificationQuery(null!, Catalog));
        Assert.Equal("classifier", ex.ParamName);
    }

    [Fact]
    public void Constructor_rejects_null_profiles()
    {
        var ex = Assert.Throws<ArgumentNullException>(() => new ArchiveClassificationQuery(new RecordingClassifier(_ => throw new InvalidOperationException()), null!));
        Assert.Equal("profiles", ex.ParamName);
    }

    [Fact]
    public void Constructor_rejects_empty_catalog()
    {
        var ex = Assert.Throws<ArgumentException>(() => new ArchiveClassificationQuery(new RecordingClassifier(_ => throw new InvalidOperationException()), []));
        Assert.Equal("profiles", ex.ParamName);
    }

    [Fact]
    public void Evaluate_rejects_null_staging_without_classifying()
    {
        var classifier = new RecordingClassifier(p => Result(p.AdapterId, ClassificationStatus.Ready));
        var query = new ArchiveClassificationQuery(classifier, Catalog);

        var ex = Assert.Throws<ArgumentNullException>(() => query.Evaluate(null!, Catalog[0].AdapterId));

        Assert.Equal("staging", ex.ParamName);
        Assert.Empty(classifier.Calls);
    }

    private sealed class RecordingClassifier(Func<GameProfile, ClassificationResult> respond) : IPackageClassifier
    {
        public List<(StagingResult Staging, GameProfile Profile)> Calls { get; } = [];

        public ClassificationResult Classify(StagingResult staging, GameProfile profile)
        {
            Calls.Add((staging, profile));
            return respond(profile);
        }
    }
}
