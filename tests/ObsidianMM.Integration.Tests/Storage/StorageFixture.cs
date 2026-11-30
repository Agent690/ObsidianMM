using ObsidianMM.Core.Storage;
using ObsidianMM.Infrastructure.Database;

namespace ObsidianMM.Integration.Tests.Storage;

/// <summary>Fresh temporary State and Library roots per test. Never touches the real app data folder.</summary>
public abstract class StorageFixture : IDisposable
{
    protected StorageFixture()
    {
        Root = Path.Combine(Path.GetTempPath(), "ObsidianMM.Tests", Guid.NewGuid().ToString("N"));
        Paths = StoragePaths.Create(Path.Combine(Root, "State"), Path.Combine(Root, "Library"));
        Directory.CreateDirectory(Paths.StateRoot);
    }

    protected string Root { get; }

    protected StoragePaths Paths { get; }

    protected ObsidianDatabase CreateDatabase(IReadOnlyList<Migration>? migrations = null) =>
        new(Paths.DatabasePath, Paths.DatabaseBackupsDirectory, migrations);

    protected string WriteSourceFile(string name, byte[] content)
    {
        var dir = Path.Combine(Root, "Downloads");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, name);
        File.WriteAllBytes(path, content);
        return path;
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (!disposing || !Directory.Exists(Root))
        {
            return;
        }

        // Library archives are read-only by design; clear the flag so the fixture can be removed.
        foreach (var file in Directory.EnumerateFiles(Root, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        Directory.Delete(Root, recursive: true);
    }
}
