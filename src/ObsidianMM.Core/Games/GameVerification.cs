namespace ObsidianMM.Core.Games;

/// <summary>
/// A successful verification check on one installation (Phase 11). It proves that ObsidianMM can safely write to and
/// clean up this game's mods folder on this exact game build. It does not prove that the game loads a given mod; that
/// is confirmed separately by the owner (<see cref="LoadConfirmedUtc"/>).
/// </summary>
/// <param name="Fingerprint">Build ID plus executable size and timestamp. A game update changes it and voids the record.</param>
/// <param name="BackupPath">Where the mods folder was backed up before the check.</param>
public sealed record GameVerificationRecord(
    long Id,
    long InstallationId,
    string AdapterId,
    string Fingerprint,
    string? BuildId,
    DateTimeOffset VerifiedUtc,
    string BackupPath,
    DateTimeOffset? LoadConfirmedUtc)
{
    /// <summary>The check also wrote and removed a test file next to the game executable, where frameworks go (Phase 15).</summary>
    public bool FrameworksChecked { get; init; }
}

public interface IGameVerificationStore
{
    GameVerificationRecord Record(long installationId, string adapterId, string fingerprint, string? buildId, string backupPath, bool frameworksChecked = false);

    /// <summary>The newest record that has not been revoked, whatever its fingerprint.</summary>
    GameVerificationRecord? GetActive(long installationId);

    void ConfirmLoad(long recordId);

    void Revoke(long installationId);
}

/// <summary>Reads the current build ID of an install, if the store exposes one (Steam app manifests).</summary>
public interface IGameBuildReader
{
    string? ReadBuildId(GameProfile profile, string gameRoot);
}

public enum VerificationState
{
    /// <summary>The bundled profile itself is verified.</summary>
    ProfileVerified,

    /// <summary>This installation passed the check on its current build.</summary>
    Verified,

    /// <summary>Never checked, or the record was revoked.</summary>
    NotVerified,

    /// <summary>Checked, but the game changed since (update or different files). Must be checked again.</summary>
    Outdated,
}

public sealed record VerificationStatus(VerificationState State, GameProfile EffectiveProfile, GameVerificationRecord? Record, string Message)
{
    /// <summary>Fingerprint of the game build right now (null if the executable is missing). Compatibility notes are tied to it.</summary>
    public string? CurrentFingerprint { get; init; }

    public bool AllowsChanges => State is VerificationState.ProfileVerified or VerificationState.Verified;

    /// <summary>
    /// Frameworks and code mods may be deployed: the game is verified and the check also covered the framework folder.
    /// A bundled verified profile counts only for frameworks the profile itself marks verified.
    /// </summary>
    public bool AllowsFrameworks => EffectiveProfile.Frameworks.Count > 0 && State switch
    {
        VerificationState.Verified => Record?.FrameworksChecked == true,
        VerificationState.ProfileVerified => EffectiveProfile.Frameworks.All(f => f.IsVerified),
        _ => false,
    };
}

public static class GameVerificationRules
{
    /// <summary>
    /// The profile to use for an installation: verified only if the bundled profile is, or if an active record matches
    /// the current fingerprint. Anything else keeps it unverified, so installs stay dry runs.
    /// </summary>
    public static VerificationStatus Evaluate(GameProfile profile, GameVerificationRecord? record, string? currentFingerprint)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (profile.IsVerified)
        {
            return new(VerificationState.ProfileVerified, profile, record, $"{profile.DisplayName} support is verified.");
        }

        if (record is null || !string.Equals(record.AdapterId, profile.AdapterId, StringComparison.Ordinal))
        {
            return new(VerificationState.NotVerified, profile, null,
                $"{profile.DisplayName} has not been checked on this PC yet. Installs are a dry run until you run the verification check.");
        }

        if (currentFingerprint is null || !string.Equals(record.Fingerprint, currentFingerprint, StringComparison.Ordinal))
        {
            return new(VerificationState.Outdated, profile, record,
                "The game changed since it was checked (for example an update). Run the verification check again before changing mods.");
        }

        var load = record.LoadConfirmedUtc is null
            ? " You have not yet confirmed that a mod loads in game."
            : " You confirmed that mods load in game.";
        return new(VerificationState.Verified, profile with { IsVerified = true }, record,
            $"Checked on this PC{(record.BuildId is null ? string.Empty : $" (build {record.BuildId})")}." + load);
    }
}
