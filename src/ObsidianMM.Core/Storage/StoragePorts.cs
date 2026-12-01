namespace ObsidianMM.Core.Storage;

/// <summary>An archive stored immutably in the library, addressed by its SHA-256.</summary>
/// <param name="Sha256">Lower-case hex SHA-256 of the exact bytes stored.</param>
/// <param name="RelativePath">Path relative to the library root, e.g. <c>archives/ab/abcd….zip</c>.</param>
public sealed record StoredArchive(string Sha256, long SizeBytes, string RelativePath);

/// <summary>Result of re-hashing a stored archive.</summary>
public enum ArchiveIntegrity
{
    Verified,
    Missing,
    Drifted,
}

/// <summary>
/// Immutable, content-addressed archive store. Imported bytes never change after storage,
/// and the library never deletes content on its own (reference-safe cleanup comes later, explicitly confirmed).
/// </summary>
public interface IContentLibrary
{
    StoredArchive Import(string sourcePath, CancellationToken cancellationToken = default);

    ArchiveIntegrity Verify(StoredArchive archive, CancellationToken cancellationToken = default);

    /// <summary>The stored archive with this SHA-256, if the library has it. Does not re-hash; use <see cref="Verify"/>.</summary>
    StoredArchive? Find(string sha256);

    /// <summary>Removes leftovers from interrupted imports. Only touches the library's own temp folder.</summary>
    int ReconcileTemporaryFiles();
}

/// <summary>Secrets (API keys, tokens) encrypted for the current Windows user. Never written in plain text.</summary>
public interface ISecretStore
{
    void Set(string name, string secret);

    bool TryGet(string name, out string secret);

    /// <summary>Returns true if a secret was removed.</summary>
    bool Remove(string name);
}

/// <summary>A library archive that nothing uses any more: no installed or pending mod version, import or found download.</summary>
public sealed record UnusedArchive(long Id, string Sha256, string OriginalFileName, long SizeBytes, string StoredRelativePath, DateTimeOffset ImportedUtc);

/// <summary>Which library archives are still in use (Phase 17 storage manager).</summary>
public interface IArchiveUsage
{
    IReadOnlyList<UnusedArchive> ListUnused();

    /// <summary>
    /// Forgets an archive if it is still unused right now, and returns its stored path so the file can be deleted.
    /// Returns null (and changes nothing) if something started using it.
    /// </summary>
    string? ForgetIfUnused(long archiveId);
}
