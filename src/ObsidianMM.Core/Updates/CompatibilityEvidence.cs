using System.Diagnostics.CodeAnalysis;

namespace ObsidianMM.Core.Updates;

/// <summary>What the latest compatibility note means for a mod version on the game build in use now.</summary>
public enum CompatibilityStanding
{
    /// <summary>The current game build is not known (null, empty or blank).</summary>
    BuildNotKnown,

    /// <summary>No note counts on this build.</summary>
    None,

    /// <summary>The latest note is the owner's "works" from another build, or one that no longer counts.</summary>
    Earlier,

    /// <summary>The latest note is the owner's "works" on this exact build and still counts.</summary>
    Confirmed,

    /// <summary>The latest note is the owner's "not working" on this exact build and still counts.</summary>
    Broken,

    /// <summary>The latest note on this exact build asks for a review, or did not come from the owner.</summary>
    Review,
}

/// <summary>
/// The one rule for reading compatibility evidence (A03a). Only the latest note per version and installation counts;
/// an older note is never used in its place, whatever it says. A note confirms or breaks a version only when it came
/// from the owner, was made on exactly the current build and has not been invalidated. Pure: nothing is stored.
/// </summary>
public static class CompatibilityEvidence
{
    /// <summary>The source written when the owner marks a mod as working or not working.</summary>
    public const string OwnerSource = "owner";

    public static bool IsKnownBuild([NotNullWhen(true)] string? build) => !string.IsNullOrWhiteSpace(build);

    public static bool IsOwner(string? source) => string.Equals(source, OwnerSource, StringComparison.Ordinal);

    /// <param name="latest">The latest note for this version on this installation, or null when there is none.</param>
    /// <param name="currentBuild">The fingerprint of the game build in use now.</param>
    public static CompatibilityStanding Classify(CompatibilityRecord? latest, string? currentBuild)
    {
        if (!IsKnownBuild(currentBuild))
        {
            return CompatibilityStanding.BuildNotKnown;
        }

        if (latest is null)
        {
            return CompatibilityStanding.None;
        }

        var current = !latest.Invalidated && string.Equals(latest.GameBuild, currentBuild, StringComparison.Ordinal);
        if (!IsOwner(latest.Source))
        {
            // Kept in the database, but never a confirmation.
            return current ? CompatibilityStanding.Review : CompatibilityStanding.None;
        }

        if (!current)
        {
            // "Earlier" needs a known earlier build: a note with no build of its own says nothing about this one.
            return latest.State == CompatibilityState.Tested && IsKnownBuild(latest.GameBuild)
                ? CompatibilityStanding.Earlier
                : CompatibilityStanding.None;
        }

        return latest.State switch
        {
            CompatibilityState.Tested => CompatibilityStanding.Confirmed,
            CompatibilityState.Incompatible => CompatibilityStanding.Broken,
            _ => CompatibilityStanding.Review,
        };
    }
}
