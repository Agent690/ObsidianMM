using ObsidianMM.Core.Archives;
using ObsidianMM.Core.Games;

namespace ObsidianMM.Core.Classification;

public enum PackageKind
{
    /// <summary>One or more Unreal .pak files (with optional .sig).</summary>
    PakMod,

    /// <summary>Unreal IoStore set: matching .pak, .utoc and .ucas files.</summary>
    IoStoreMod,

    /// <summary>UE4SS script mod (Lua or C++ in a mod folder). Needs the UE4SS framework.</summary>
    ScriptMod,

    /// <summary>A mod framework or native code (DLL/ASI), e.g. UE4SS itself.</summary>
    Framework,

    Unknown,

    /// <summary>A C# mod for CSharpLoader. Needs the CSharpLoader framework.</summary>
    CSharpMod,
}

public enum ClassificationStatus
{
    /// <summary>Recognised, supported and unambiguous. Installable once installation exists.</summary>
    Ready,

    /// <summary>Recognised, but the archive offers alternatives; the user must choose.</summary>
    NeedsChoice,

    /// <summary>Recognised but not supported yet (for example script mods before framework support).</summary>
    Unsupported,

    /// <summary>Layout not recognised, or incomplete. Stops; nothing is guessed.</summary>
    Unknown,
}

/// <summary>A staged file and where it would be deployed, relative to the game root.</summary>
public sealed record TargetFile(string SourceRelativePath, string TargetRelativePath, string Sha256, long SizeBytes);

/// <summary>One selectable option in an archive that ships alternatives (e.g. "Option A" and "Option B" folders).</summary>
public sealed record PackageVariant(string Id, string Name, IReadOnlyList<TargetFile> Files);

/// <summary>A declared requirement such as a framework or another mod.</summary>
public sealed record Requirement(string Id, string Name, string? MinimumVersion, string Reason);

/// <summary>
/// What a staged archive is and what installing it would do. Pure description; nothing has been written.
/// </summary>
public sealed record ClassificationResult(
    string AdapterId,
    PackageKind Kind,
    ClassificationStatus Status,
    IReadOnlyList<TargetFile> Files,
    IReadOnlyList<PackageVariant> Variants,
    bool VariantsAreExclusive,
    IReadOnlyList<string> Ignored,
    IReadOnlyList<Requirement> Requirements,
    IReadOnlyList<string> Problems,
    IReadOnlyList<string> Warnings,
    string Fingerprint)
{
    public bool CanInstall => Status == ClassificationStatus.Ready;

    /// <summary>Files to install for the chosen variants. Throws if the choice is invalid.</summary>
    public IReadOnlyList<TargetFile> Resolve(IReadOnlyCollection<string> chosenVariantIds)
    {
        ArgumentNullException.ThrowIfNull(chosenVariantIds);
        if (Status == ClassificationStatus.Ready)
        {
            return Files;
        }

        if (Status != ClassificationStatus.NeedsChoice)
        {
            throw new InvalidOperationException("This package cannot be installed.");
        }

        var chosen = Variants.Where(v => chosenVariantIds.Contains(v.Id)).ToList();
        if (chosen.Count == 0 || chosen.Count != chosenVariantIds.Count || (VariantsAreExclusive && chosen.Count > 1))
        {
            throw new InvalidOperationException(VariantsAreExclusive ? "Choose exactly one option." : "Choose at least one option.");
        }

        var files = chosen.SelectMany(v => v.Files).ToList();
        var keys = files.Select(f => ArchivePathRules.CollisionKey(f.TargetRelativePath));
        if (keys.Distinct(StringComparer.Ordinal).Count() != files.Count)
        {
            throw new InvalidOperationException("The chosen options would install the same file twice.");
        }

        return files;
    }
}

/// <summary>Decides what a staged archive is for a given game. Must never write anything.</summary>
public interface IPackageClassifier
{
    ClassificationResult Classify(StagingResult staging, GameProfile profile);
}

public enum ConflictKind
{
    /// <summary>A file not installed by ObsidianMM is already at the target. Installation would be refused.</summary>
    UnmanagedFile,

    /// <summary>Another installed mod owns the target with different content. Installation would be refused.</summary>
    OtherModDifferentContent,

    /// <summary>Another installed mod already has the identical file. It would be shared, not rewritten.</summary>
    SharedIdentical,
}

public sealed record Conflict(ConflictKind Kind, string TargetRelativePath, string Detail)
{
    public bool Blocks => Kind != ConflictKind.SharedIdentical;
}
