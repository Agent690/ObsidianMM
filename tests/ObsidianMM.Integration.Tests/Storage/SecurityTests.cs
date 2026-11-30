using System.Runtime.Versioning;
using System.Text;
using ObsidianMM.Core.Storage;
using ObsidianMM.Infrastructure.Database;
using ObsidianMM.Infrastructure.Security;
using ObsidianMM.Infrastructure.Storage;

namespace ObsidianMM.Integration.Tests.Storage;

/// <summary>DPAPI and ACL behaviour is Windows-only; CI runs these on windows-latest.</summary>
[SupportedOSPlatform("windows")]
public sealed class SecurityTests : StorageFixture
{
    [Fact]
    public void Secret_round_trips_and_is_not_stored_in_plain_text()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var store = new DpapiSecretStore(Paths.SecretsDirectory);
        const string apiKey = "nexus-PERSONAL-api-key-1234567890";

        store.Set("nexus.apikey", apiKey);

        Assert.True(store.TryGet("nexus.apikey", out var read));
        Assert.Equal(apiKey, read);

        var onDisk = File.ReadAllBytes(Path.Combine(Paths.SecretsDirectory, "nexus.apikey.secret"));
        Assert.DoesNotContain("PERSONAL", Encoding.UTF8.GetString(onDisk), StringComparison.Ordinal);
        Assert.DoesNotContain("PERSONAL", Encoding.Unicode.GetString(onDisk), StringComparison.Ordinal);
        Assert.Empty(Directory.GetFiles(Paths.SecretsDirectory, "*.tmp"));
    }

    [Fact]
    public void Tampered_or_swapped_secrets_are_rejected()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var store = new DpapiSecretStore(Paths.SecretsDirectory);
        store.Set("a", "first");
        store.Set("b", "second");

        // Swap: a blob stored under one name must not decrypt under another.
        File.Copy(Path.Combine(Paths.SecretsDirectory, "a.secret"), Path.Combine(Paths.SecretsDirectory, "b.secret"), overwrite: true);
        Assert.False(store.TryGet("b", out _));

        // Tamper: flip a byte.
        var path = Path.Combine(Paths.SecretsDirectory, "a.secret");
        var blob = File.ReadAllBytes(path);
        blob[^5] ^= 0x55;
        File.WriteAllBytes(path, blob);
        Assert.False(store.TryGet("a", out var value));
        Assert.Equal(string.Empty, value);
    }

    [Fact]
    public void Secret_remove_and_missing()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var store = new DpapiSecretStore(Paths.SecretsDirectory);
        Assert.False(store.TryGet("never-set", out _));
        store.Set("token", "x");

        Assert.True(store.Remove("token"));
        Assert.False(store.Remove("token"));
        Assert.False(store.TryGet("token", out _));
    }

    [Theory]
    [InlineData("../escape")]
    [InlineData("..")]
    [InlineData("UPPER")]
    [InlineData("has space")]
    [InlineData("c:\\abs")]
    [InlineData("")]
    public void Secret_names_cannot_form_paths(string name)
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var store = new DpapiSecretStore(Paths.SecretsDirectory);
        Assert.Throws<ArgumentException>(() => store.Set(name, "x"));
    }

    [Fact]
    public void Private_directories_grant_only_the_user_and_system()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var dir = Path.Combine(Root, "private");
        PrivateDirectory.Ensure(dir);

        Assert.True(PrivateDirectory.IsPrivate(dir));
    }

    [Fact]
    public void Junctions_are_refused_as_storage_folders()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var target = Path.Combine(Root, "real");
        var link = Path.Combine(Root, "link");
        Directory.CreateDirectory(target);
        try
        {
            Directory.CreateSymbolicLink(link, target);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            // Creating symlinks needs Developer Mode or admin; fall back to a junction via mklink /J.
            var psi = new System.Diagnostics.ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{target}\"")
            {
                CreateNoWindow = true,
                UseShellExecute = false,
            };
            using var p = System.Diagnostics.Process.Start(psi)!;
            p.WaitForExit();
            Assert.Equal(0, p.ExitCode);
        }

        Assert.Throws<IOException>(() => PrivateDirectory.Ensure(link));
        Directory.Delete(link);
    }

    [Fact]
    public void Bootstrap_creates_private_layout_and_reconciles()
    {
        var db = CreateDatabase();
        var library = new FileContentLibrary(Paths);
        var queue = new SqliteTaskQueue(db);

        var first = StorageBootstrapper.Initialize(Paths, db, library, queue);

        Assert.Equal(Schema.LatestVersion, db.GetVersion());
        Assert.Equal(0, first.RemovedTemporaryFiles);
        foreach (var dir in new[] { Paths.JournalDirectory, Paths.SecretsDirectory, Paths.ArchivesDirectory, Paths.StagingDirectory, Paths.BackupsDirectory, Paths.LibraryTempDirectory })
        {
            Assert.True(Directory.Exists(dir), dir);
            if (OperatingSystem.IsWindows())
            {
                Assert.True(PrivateDirectory.IsPrivate(dir), dir);
            }
        }

        // Crash leftovers and an interrupted job are handled on the next start.
        File.WriteAllBytes(Path.Combine(Paths.LibraryTempDirectory, "x.partial"), [1, 2, 3]);
        queue.Enqueue("deploy", "p", "{}", mutatesGameFiles: true);
        queue.TryClaimNext();

        var second = StorageBootstrapper.Initialize(Paths, db, library, queue);

        Assert.Equal(1, second.RemovedTemporaryFiles);
        Assert.Equal(1, second.Tasks.RecoveryBlocked);
        Assert.Null(second.DatabaseBackup);
    }
}

public class StoragePathsTests
{
    private static readonly string Base = OperatingSystem.IsWindows() ? @"C:\Users\Test\AppData\Local" : "/home/test/.local/share";

    [Fact]
    public void Default_layout_separates_state_and_library()
    {
        var paths = StoragePaths.CreateDefault(Base);

        Assert.EndsWith(Path.Combine("ObsidianMM", "State"), paths.StateRoot, StringComparison.Ordinal);
        Assert.EndsWith(Path.Combine("ObsidianMM", "Library"), paths.LibraryRoot, StringComparison.Ordinal);
        Assert.StartsWith(paths.StateRoot, paths.DatabasePath, StringComparison.Ordinal);
        Assert.StartsWith(paths.LibraryRoot, paths.ArchivesDirectory, StringComparison.Ordinal);
    }

    [Fact]
    public void Overlapping_roots_are_rejected()
    {
        var root = Path.Combine(Base, "X");
        Assert.Throws<ArgumentException>(() => StoragePaths.Create(root, root));
        Assert.Throws<ArgumentException>(() => StoragePaths.Create(root, Path.Combine(root, "Library")));
        Assert.Throws<ArgumentException>(() => StoragePaths.Create(Path.Combine(root, "State"), root));
    }

    [Fact]
    public void Overlap_check_ignores_case_and_trailing_separators()
    {
        var root = Path.Combine(Base, "Mods");
        Assert.True(PathRules.IsSameOrInside(root, root.ToUpperInvariant() + Path.DirectorySeparatorChar));
        Assert.False(PathRules.IsSameOrInside(root, root + "Extra"));
    }

    [Fact]
    public void Relative_and_drive_root_paths_are_rejected()
    {
        Assert.Throws<ArgumentException>(() => StoragePaths.Create("relative", Path.Combine(Base, "L")));
        var driveRoot = OperatingSystem.IsWindows() ? @"C:\" : "/";
        Assert.Throws<ArgumentException>(() => StoragePaths.Create(driveRoot, Path.Combine(Base, "L")));
    }

    [Fact]
    public void Device_paths_are_rejected()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        Assert.Throws<ArgumentException>(() => StoragePaths.Create(@"\\?\C:\State", @"C:\Library"));
    }
}
