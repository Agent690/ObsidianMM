namespace ObsidianMM.Core.Storage;

/// <summary>
/// Where ObsidianMM keeps its own data (blueprint §4). Two roots that must not overlap:
/// <list type="bullet">
/// <item><b>State</b>: database, durable journal, protected secrets. Small, app-private.</item>
/// <item><b>Library</b>: immutable archives, private staging, verified backups. Large, user-relocatable.</item>
/// </list>
/// Pure path arithmetic; no I/O.
/// </summary>
public sealed record StoragePaths
{
    private StoragePaths(string stateRoot, string libraryRoot)
    {
        StateRoot = stateRoot;
        LibraryRoot = libraryRoot;
    }

    public string StateRoot { get; }

    public string LibraryRoot { get; }

    public string DatabasePath => Path.Combine(StateRoot, "obsidianmm.db");

    public string JournalDirectory => Path.Combine(StateRoot, "journal");

    public string SecretsDirectory => Path.Combine(StateRoot, "secrets");

    public string DatabaseBackupsDirectory => Path.Combine(StateRoot, "db-backups");

    public string ArchivesDirectory => Path.Combine(LibraryRoot, "archives");

    public string LibraryTempDirectory => Path.Combine(LibraryRoot, "tmp");

    public string StagingDirectory => Path.Combine(LibraryRoot, "staging");

    public string BackupsDirectory => Path.Combine(LibraryRoot, "backups");

    /// <summary>Save-game snapshots (Phase 17), kept apart from the deployment backups of game files.</summary>
    public string SaveSnapshotsDirectory => Path.Combine(LibraryRoot, "save-snapshots");

    /// <summary>Redacted local logs (Phase 17).</summary>
    public string LogsDirectory => Path.Combine(StateRoot, "logs");

    /// <summary>Validates and normalises both roots. Throws <see cref="ArgumentException"/> for unsafe layouts.</summary>
    public static StoragePaths Create(string stateRoot, string libraryRoot)
    {
        var state = NormalizeRoot(stateRoot, nameof(stateRoot));
        var library = NormalizeRoot(libraryRoot, nameof(libraryRoot));

        if (PathRules.IsSameOrInside(state, library) || PathRules.IsSameOrInside(library, state))
        {
            throw new ArgumentException("The state folder and the library folder must not be the same or inside each other.", nameof(libraryRoot));
        }

        return new StoragePaths(state, library);
    }

    /// <summary>Defaults under <c>%LOCALAPPDATA%\ObsidianMM</c>: <c>State</c> and <c>Library</c>.</summary>
    public static StoragePaths CreateDefault(string localAppData)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(localAppData);
        var app = Path.Combine(localAppData, "ObsidianMM");
        return Create(Path.Combine(app, "State"), Path.Combine(app, "Library"));
    }

    private static string NormalizeRoot(string root, string paramName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root, paramName);
        if (!Path.IsPathFullyQualified(root))
        {
            throw new ArgumentException("Storage folders must be absolute paths.", paramName);
        }

        if (root.StartsWith(@"\\?\", StringComparison.Ordinal) || root.StartsWith(@"\\.\", StringComparison.Ordinal))
        {
            throw new ArgumentException("Device paths are not allowed for storage folders.", paramName);
        }

        var full = Path.GetFullPath(root);
        var trimmed = Path.TrimEndingDirectorySeparator(full);
        if (string.Equals(full.TrimEnd('\\', '/'), Path.GetPathRoot(full)?.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("A drive root cannot be used as a storage folder.", paramName);
        }

        return trimmed;
    }
}

public static class PathRules
{
    /// <summary>True if <paramref name="candidate"/> equals or is inside <paramref name="root"/> (case-insensitive, Windows semantics).</summary>
    public static bool IsSameOrInside(string root, string candidate)
    {
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(candidate);

        var r = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
        var c = Path.TrimEndingDirectorySeparator(Path.GetFullPath(candidate));

        if (string.Equals(r, c, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var prefix = Path.EndsInDirectorySeparator(r) ? r : r + Path.DirectorySeparatorChar;
        return c.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }
}
