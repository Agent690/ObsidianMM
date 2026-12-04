using System.Text;

namespace ObsidianMM.Core.Archives;

/// <summary>
/// Decides whether a name stored inside an archive is a safe relative Windows path (THREAT_MODEL.md, Obsidian Shield).
/// Pure string logic, so it behaves the same on every machine and is fully unit-testable.
/// </summary>
public static class ArchivePathRules
{
    public const int MaxRelativePathChars = 240;
    public const int MaxSegmentChars = 200;
    public const int MaxDepth = 32;

    private static readonly HashSet<string> ReservedDeviceNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL", "CONIN$", "CONOUT$",
        "COM0", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9", "COM¹", "COM²", "COM³",
        "LPT0", "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9", "LPT¹", "LPT²", "LPT³",
    };

    /// <summary>Characters Windows does not allow in file names, plus path separators handled separately.</summary>
    private static readonly char[] InvalidNameChars = ['<', '>', ':', '"', '|', '?', '*'];

    /// <summary>
    /// Validates an archive entry name. On success returns a normalised relative path using backslashes
    /// (Unicode NFC, no leading or trailing separators). On failure returns null and a reason the user can read.
    /// </summary>
    public static string? Normalize(string? entryName, out string? reason)
    {
        reason = null;
        if (string.IsNullOrEmpty(entryName))
        {
            reason = "Entry has no name.";
            return null;
        }

        if (entryName.Any(char.IsControl))
        {
            reason = "Name contains control characters.";
            return null;
        }

        if (!TryNormalize(entryName, out var nfc))
        {
            reason = "Name is not valid Unicode.";
            return null;
        }

        var name = nfc!.Replace('/', '\\');

        // Absolute, UNC, device and drive-relative forms: \x, \\server, \\?\, C:, C:\.
        if (name.StartsWith('\\') || (name.Length >= 2 && name[1] == ':'))
        {
            reason = "Absolute paths are not allowed.";
            return null;
        }

        var segments = name.TrimEnd('\\').Split('\\');
        if (segments.Length > MaxDepth)
        {
            reason = "Folder nesting is too deep.";
            return null;
        }

        foreach (var segment in segments)
        {
            var problem = CheckSegment(segment);
            if (problem is not null)
            {
                reason = problem;
                return null;
            }
        }

        var result = string.Join('\\', segments);
        if (result.Length > MaxRelativePathChars)
        {
            reason = "Path is too long.";
            return null;
        }

        return result;
    }

    /// <summary>
    /// Key under which two paths collide on Windows: case-insensitive and Unicode-normalised (NFKC + upper case),
    /// so "Mod.pak", "MOD.PAK" and look-alike compatibility forms cannot overwrite each other.
    /// </summary>
    public static string CollisionKey(string normalizedPath)
    {
        ArgumentNullException.ThrowIfNull(normalizedPath);
        return normalizedPath.Normalize(NormalizationForm.FormKC).ToUpperInvariant();
    }

    private static string? CheckSegment(string segment)
    {
        if (segment.Length == 0)
        {
            return "Path contains an empty folder name.";
        }

        if (segment is "." or "..")
        {
            return "Path tries to leave the mod folder ('..').";
        }

        if (segment.Length > MaxSegmentChars)
        {
            return "A file or folder name is too long.";
        }

        if (segment.IndexOfAny(InvalidNameChars) >= 0)
        {
            // ':' also blocks NTFS alternate data streams (file.txt:hidden).
            return "Name contains characters Windows does not allow (< > : \" | ? *).";
        }

        if (segment.EndsWith('.') || segment.EndsWith(' '))
        {
            return "Names ending with a dot or space are not allowed on Windows.";
        }

        if (segment.StartsWith(' '))
        {
            return "Names starting with a space are not allowed.";
        }

        // CON, con.txt, COM1.pak and similar open devices instead of files.
        var stem = segment.Split('.')[0].TrimEnd(' ');
        if (ReservedDeviceNames.Contains(stem))
        {
            return $"'{segment}' is a reserved Windows device name.";
        }

        var tilde = stem.LastIndexOf('~');
        if (tilde >= 0 && tilde < stem.Length - 1 && stem.AsSpan(tilde + 1).IndexOfAnyExceptInRange('0', '9') < 0)
        {
            return "Windows short-name aliases are not allowed in archive or deployment paths.";
        }

        return null;
    }

    private static bool TryNormalize(string value, out string? normalized)
    {
        try
        {
            normalized = value.Normalize(NormalizationForm.FormC);
            return true;
        }
        catch (ArgumentException)
        {
            normalized = null;
            return false;
        }
    }
}
