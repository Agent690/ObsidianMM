using ObsidianMM.Core.Archives;
using ObsidianMM.Core.Classification;
using ObsidianMM.Core.Games;

namespace ObsidianMM.Games.Classification;

/// <summary>
/// Routes each archive through the registered descriptor of a bundled game (<see cref="GameProfiles.Adapters"/>).
/// <para>
/// The profile must be the registered one. The only accepted difference is <see cref="GameProfile.IsVerified"/>, because
/// the per-installation check hands out <c>profile with { IsVerified = true }</c>. Such a clone shares every list with the
/// registered profile, so record equality after resetting <c>IsVerified</c> matches it, while any changed folder, file,
/// process, framework or save list does not. A matched archive is classified against the registered profile, never the
/// caller's copy.
/// </para>
/// <para>
/// Anything else (unknown ID, changed profile, unknown schema or classifier kind) is refused: nothing is mapped and
/// nothing can be installed. Capabilities are not consulted; they never allow a write.
/// </para>
/// </summary>
public sealed class BundledPackageClassifier : IPackageClassifier
{
    private const string NotBundledProblem =
        "This game profile does not match a game bundled with ObsidianMM, so the archive was not checked. Nothing will be installed.";

    private const string NotSupportedProblem =
        "This version of ObsidianMM cannot check archives for this game. Nothing will be installed.";

    private readonly UnrealPackageClassifier unreal = new();

    public ClassificationResult Classify(StagingResult staging, GameProfile profile)
    {
        ArgumentNullException.ThrowIfNull(staging);
        ArgumentNullException.ThrowIfNull(profile);

        var adapter = GameProfiles.FindAdapter(profile.AdapterId);
        if (adapter is null || !IsRegisteredProfile(adapter.Profile, profile))
        {
            return Refused(profile.AdapterId, NotBundledProblem);
        }

        if (adapter.SchemaVersion != BundledGameAdapter.CurrentSchemaVersion)
        {
            return Refused(profile.AdapterId, NotSupportedProblem);
        }

        return adapter.ClassifierKind switch
        {
            GameClassifierKind.UnrealPackage => unreal.Classify(staging, adapter.Profile),
            _ => Refused(profile.AdapterId, NotSupportedProblem),
        };
    }

    private static bool IsRegisteredProfile(GameProfile registered, GameProfile candidate) =>
        ReferenceEquals(registered, candidate) || registered == candidate with { IsVerified = registered.IsVerified };

    private static ClassificationResult Refused(string adapterId, string problem) => new(
        adapterId,
        PackageKind.Unknown,
        ClassificationStatus.Unsupported,
        Files: [],
        Variants: [],
        VariantsAreExclusive: false,
        Ignored: [],
        Requirements: [],
        Problems: [problem],
        Warnings: [],
        Fingerprint: string.Empty);
}
