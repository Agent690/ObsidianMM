namespace ObsidianMM.Core.Games;

/// <summary>
/// A mod framework that a game profile knows the exact layout of (Phase 15). Frameworks are code that runs inside the
/// game, so they are only offered where the profile lists them, only after the installation's framework folder check,
/// and only with the owner's explicit consent for each install. Paths are relative to the game root.
/// </summary>
/// <param name="Id">Stable id used for requirements, for example "ue4ss".</param>
/// <param name="InstallRelativePath">The folder next to the game executable that the framework is installed into.</param>
/// <param name="ProxyFileName">The DLL the game loads at startup that starts the framework (for example dwmapi.dll).</param>
/// <param name="FolderName">The framework's own folder inside <paramref name="InstallRelativePath"/>.</param>
/// <param name="SignatureFile">A file inside <paramref name="FolderName"/> that identifies the framework.</param>
/// <param name="ModsFolder">Where the framework loads its mods from, relative to <paramref name="FolderName"/>.</param>
public sealed record FrameworkProfile(
    string Id,
    string DisplayName,
    string InstallRelativePath,
    string ProxyFileName,
    string FolderName,
    string SignatureFile,
    string ModsFolder)
{
    /// <summary>True only after this framework is confirmed on a recorded game build. Until then each owner confirms it.</summary>
    public bool IsVerified { get; init; }

    /// <summary>Where the official releases and instructions are.</summary>
    public string? Homepage { get; init; }

    /// <summary>What kind of mods this framework loads, in plain words.</summary>
    public string Loads { get; init; } = string.Empty;

    /// <summary>The framework's official GitHub repository ("owner/name"), where its releases are downloaded from. Null: no downloads.</summary>
    public string? ReleaseRepository { get; init; }

    /// <summary>A regular expression for the release asset that is the framework itself (other assets are ignored).</summary>
    public string? ReleaseAssetPattern { get; init; }

    public string ProxyTarget => InstallRelativePath + "\\" + ProxyFileName;

    public string FolderTarget => InstallRelativePath + "\\" + FolderName;

    public string ModsTarget => FolderTarget + "\\" + ModsFolder;
}

/// <summary>What a set of deployed files means for frameworks: which one it provides, or which one it needs.</summary>
public sealed record FrameworkRole(FrameworkProfile? Provides, FrameworkProfile? Requires)
{
    public static FrameworkRole None { get; } = new(null, null);

    public bool IsCode => Provides is not null || Requires is not null;
}

public static class DeployRoots
{
    /// <summary>All folders a profile allows deployment into: the mods folder, framework folders and framework mod folders.</summary>
    public static IReadOnlyList<string> All(GameProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        return [profile.ModsRelativePath, .. profile.Frameworks.SelectMany(f => new[] { f.InstallRelativePath, f.ModsTarget })];
    }

    /// <summary>
    /// The deepest allowed folder that contains every target. Plain mods resolve to the mods folder, framework mods to
    /// their framework's mods folder, and frameworks themselves to the folder next to the game executable. Targets
    /// outside every allowed folder resolve to the mods folder, which the deployment pipeline then refuses.
    /// </summary>
    public static string For(GameProfile profile, IEnumerable<string> targets)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(targets);
        var list = targets.ToList();
        if (list.Count == 0)
        {
            return profile.ModsRelativePath;
        }

        return All(profile)
            .Where(root => list.All(t => IsInside(root, t)))
            .OrderByDescending(root => root.Length)
            .FirstOrDefault() ?? profile.ModsRelativePath;
    }

    /// <summary>Which framework a set of targets provides or requires. Derived from paths only, so it cannot drift.</summary>
    public static FrameworkRole Role(GameProfile profile, IEnumerable<string> targets)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(targets);
        var list = targets.ToList();
        if (list.Count == 0)
        {
            return FrameworkRole.None;
        }

        foreach (var framework in profile.Frameworks)
        {
            if (list.Any(t => string.Equals(t, framework.ProxyTarget, StringComparison.OrdinalIgnoreCase)))
            {
                return new FrameworkRole(framework, null);
            }

            if (list.All(t => IsInside(framework.ModsTarget, t)))
            {
                return new FrameworkRole(null, framework);
            }
        }

        return FrameworkRole.None;
    }

    public static bool IsInside(string root, string target) =>
        target.Length > root.Length + 1
        && target.StartsWith(root, StringComparison.OrdinalIgnoreCase)
        && target[root.Length] == '\\';
}
