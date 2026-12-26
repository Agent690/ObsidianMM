using ObsidianMM.Core.Archives;
using ObsidianMM.Core.Classification;
using ObsidianMM.Core.Games;

namespace ObsidianMM.Application.Mods;

/// <summary>
/// Outcome of classifying a staged archive. <see cref="ActiveProfile"/> is the profile matched by the active adapter id
/// (null when falling back); <see cref="Displayed"/> is the result to show; <see cref="FittingProfiles"/> lists profiles
/// whose classification was Ready or NeedsChoice during fallback (always empty when an active profile matched).
/// </summary>
public sealed record ArchiveClassificationResult(
    GameProfile? ActiveProfile,
    ClassificationResult Displayed,
    IReadOnlyList<GameProfile> FittingProfiles);

/// <summary>
/// Pure query choosing which game profile(s) a staged archive is classified against. Does not reinterpret statuses.
/// </summary>
public sealed class ArchiveClassificationQuery
{
    private readonly IPackageClassifier _classifier;
    private readonly GameProfile[] _profiles;

    public ArchiveClassificationQuery(IPackageClassifier classifier, IReadOnlyList<GameProfile> profiles)
    {
        ArgumentNullException.ThrowIfNull(classifier);
        ArgumentNullException.ThrowIfNull(profiles);
        if (profiles.Count == 0)
        {
            throw new ArgumentException("At least one game profile is required.", nameof(profiles));
        }

        _classifier = classifier;
        _profiles = [.. profiles];
    }

    public ArchiveClassificationResult Evaluate(StagingResult staging, string? activeAdapterId)
    {
        ArgumentNullException.ThrowIfNull(staging);

        if (activeAdapterId is not null)
        {
            foreach (var profile in _profiles)
            {
                if (string.Equals(profile.AdapterId, activeAdapterId, StringComparison.Ordinal))
                {
                    var selected = _classifier.Classify(staging, profile);
                    return new ArchiveClassificationResult(profile, selected, []);
                }
            }
        }

        var fitting = new List<GameProfile>();
        ClassificationResult? firstResult = null;
        ClassificationResult? firstFit = null;
        foreach (var profile in _profiles)
        {
            var result = _classifier.Classify(staging, profile);
            firstResult ??= result;
            if (result.Status is ClassificationStatus.Ready or ClassificationStatus.NeedsChoice)
            {
                fitting.Add(profile);
                firstFit ??= result;
            }
        }

        return new ArchiveClassificationResult(null, firstFit ?? firstResult!, fitting);
    }
}
