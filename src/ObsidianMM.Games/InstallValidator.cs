using ObsidianMM.Core.Games;

namespace ObsidianMM.Games;

/// <summary>
/// Checks that a folder really is an install of a game: absolute path, real folder (not a link or junction),
/// and every required file and folder present. Read-only. Never accepts a path just because the user typed it.
/// </summary>
public static class InstallValidator
{
    /// <summary>How far up the tree to look when the user picks a folder inside the game.</summary>
    private const int MaxParentLevels = 4;

    public static InstallValidation Validate(GameProfile profile, string rootPath)
    {
        ArgumentNullException.ThrowIfNull(profile);

        if (string.IsNullOrWhiteSpace(rootPath) || !Path.IsPathFullyQualified(rootPath))
        {
            return new InstallValidation(false, rootPath ?? string.Empty, [$"Choose a full folder path, for example D:\\SteamLibrary\\steamapps\\common\\{profile.DisplayName}."], null);
        }

        if (rootPath.StartsWith(@"\\?\", StringComparison.Ordinal) || rootPath.StartsWith(@"\\.\", StringComparison.Ordinal))
        {
            return new InstallValidation(false, rootPath, ["Device paths are not supported."], null);
        }

        string root;
        try
        {
            root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(rootPath));
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return new InstallValidation(false, rootPath, ["The folder path is not valid."], null);
        }

        var dir = new DirectoryInfo(root);
        if (!dir.Exists)
        {
            return new InstallValidation(false, root, ["The folder does not exist."], null);
        }

        if (IsLink(dir))
        {
            return new InstallValidation(false, root, ["The folder is a link or junction. Choose the real game folder."], null);
        }

        var problems = MissingParts(profile, root);
        if (problems.Count == 0)
        {
            return InstallValidation.Valid(root);
        }

        return new InstallValidation(false, root, problems, FindRootAbove(profile, dir));
    }

    private static List<string> MissingParts(GameProfile profile, string root)
    {
        var problems = new List<string>();

        foreach (var file in profile.RequiredFiles)
        {
            var info = new FileInfo(Path.Combine(root, ToPlatform(file)));
            if (!info.Exists)
            {
                problems.Add($"Missing {file}.");
            }
            else if (IsLink(info))
            {
                problems.Add($"{file} is a link, not the game's own file.");
            }
        }

        foreach (var folder in profile.RequiredDirectories)
        {
            var info = new DirectoryInfo(Path.Combine(root, ToPlatform(folder)));
            if (!info.Exists)
            {
                problems.Add($"Missing folder {folder}.");
            }
            else if (IsLink(info))
            {
                problems.Add($"{folder} is a link or junction.");
            }
        }

        return problems;
    }

    /// <summary>If the user picked a folder inside the game (for example b1\Binaries), find the real root above it.</summary>
    private static string? FindRootAbove(GameProfile profile, DirectoryInfo start)
    {
        var current = start.Parent;
        for (var level = 0; level < MaxParentLevels && current is not null; level++, current = current.Parent)
        {
            if (!IsLink(current) && MissingParts(profile, current.FullName).Count == 0)
            {
                return Path.TrimEndingDirectorySeparator(current.FullName);
            }
        }

        return null;
    }

    private static bool IsLink(FileSystemInfo info) =>
        info.Attributes.HasFlag(FileAttributes.ReparsePoint) || info.LinkTarget is not null;

    /// <summary>Profile paths use backslashes; convert for the current OS so fixtures also work in non-Windows tooling.</summary>
    internal static string ToPlatform(string relative) => relative.Replace('\\', Path.DirectorySeparatorChar);
}
