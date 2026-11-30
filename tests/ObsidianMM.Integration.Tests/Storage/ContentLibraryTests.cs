using System.Security.Cryptography;
using ObsidianMM.Core.Storage;
using ObsidianMM.Infrastructure.Storage;

namespace ObsidianMM.Integration.Tests.Storage;

public sealed class ContentLibraryTests : StorageFixture
{
    private static byte[] Bytes(int size, int seed)
    {
        var data = new byte[size];
        new Random(seed).NextBytes(data);
        return data;
    }

    [Fact]
    public void Import_stores_content_addressed_read_only_copy()
    {
        var content = Bytes(300_000, 1);
        var source = WriteSourceFile("Cool Mod v1.2.ZIP", content);
        var library = new FileContentLibrary(Paths);

        var stored = library.Import(source);

        var expectedHash = Convert.ToHexStringLower(SHA256.HashData(content));
        Assert.Equal(expectedHash, stored.Sha256);
        Assert.Equal(content.Length, stored.SizeBytes);
        Assert.Equal($"archives/{expectedHash[..2]}/{expectedHash}.zip", stored.RelativePath);

        var full = Path.Combine(Paths.LibraryRoot, stored.RelativePath);
        Assert.Equal(content, File.ReadAllBytes(full));
        Assert.True(File.GetAttributes(full).HasFlag(FileAttributes.ReadOnly));
        Assert.Equal(content, File.ReadAllBytes(source)); // the user's original is untouched
    }

    [Fact]
    public void Identical_content_is_stored_once()
    {
        var content = Bytes(10_000, 2);
        var library = new FileContentLibrary(Paths);

        var a = library.Import(WriteSourceFile("a.zip", content));
        var b = library.Import(WriteSourceFile("copy of a.zip", content));

        Assert.Equal(a, b);
        Assert.Single(Directory.GetFiles(Paths.ArchivesDirectory, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public void Unknown_extensions_are_stored_as_bin()
    {
        var stored = new FileContentLibrary(Paths).Import(WriteSourceFile("setup.exe", Bytes(10, 3)));
        Assert.EndsWith(".bin", stored.RelativePath, StringComparison.Ordinal);
    }

    [Fact]
    public void Import_leaves_no_temporary_files()
    {
        var library = new FileContentLibrary(Paths);
        library.Import(WriteSourceFile("x.7z", Bytes(5000, 4)));

        Assert.Empty(Directory.GetFiles(Paths.LibraryTempDirectory));
    }

    [Fact]
    public void Oversized_archive_is_rejected_before_copying()
    {
        var library = new FileContentLibrary(Paths, maxArchiveBytes: 1000);

        Assert.Throws<IOException>(() => library.Import(WriteSourceFile("big.zip", Bytes(1001, 5))));
        Assert.False(Directory.Exists(Paths.ArchivesDirectory) && Directory.EnumerateFiles(Paths.ArchivesDirectory, "*", SearchOption.AllDirectories).Any());
    }

    [Fact]
    public void Cancelled_import_leaves_nothing_behind()
    {
        var library = new FileContentLibrary(Paths);
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        Assert.Throws<OperationCanceledException>(() => library.Import(WriteSourceFile("c.zip", Bytes(3_000_000, 6)), cts.Token));
        Assert.Empty(Directory.GetFiles(Paths.LibraryTempDirectory));
        Assert.Empty(Directory.GetFiles(Paths.ArchivesDirectory, "*", SearchOption.AllDirectories));
    }

    [Theory]
    [InlineData("relative.zip")]
    [InlineData("")]
    public void Relative_or_empty_source_is_rejected(string source) =>
        Assert.ThrowsAny<ArgumentException>(() => new FileContentLibrary(Paths).Import(source));

    [Fact]
    public void Missing_source_is_reported() =>
        Assert.Throws<FileNotFoundException>(() => new FileContentLibrary(Paths).Import(Path.Combine(Root, "nope.zip")));

    [Fact]
    public void Verify_detects_tampering_and_deletion()
    {
        var library = new FileContentLibrary(Paths);
        var stored = library.Import(WriteSourceFile("v.zip", Bytes(4096, 7)));
        Assert.Equal(ArchiveIntegrity.Verified, library.Verify(stored));

        var full = Path.Combine(Paths.LibraryRoot, stored.RelativePath);
        File.SetAttributes(full, FileAttributes.Normal);
        var bytes = File.ReadAllBytes(full);
        bytes[100] ^= 0xFF; // same length, different content
        File.WriteAllBytes(full, bytes);
        Assert.Equal(ArchiveIntegrity.Drifted, library.Verify(stored));

        File.Delete(full);
        Assert.Equal(ArchiveIntegrity.Missing, library.Verify(stored));
    }

    [Fact]
    public void Verify_refuses_paths_outside_the_library()
    {
        var library = new FileContentLibrary(Paths);
        var escape = new StoredArchive(new string('a', 64), 1, "../../outside.zip");

        Assert.Throws<ArgumentException>(() => library.Verify(escape));
    }

    [Fact]
    public void Leftovers_from_an_interrupted_import_are_cleaned_on_restart()
    {
        var library = new FileContentLibrary(Paths);
        var kept = library.Import(WriteSourceFile("keep.zip", Bytes(2048, 8)));

        // Simulate a crash mid-copy: partial files remain in the library's temp folder.
        File.WriteAllBytes(Path.Combine(Paths.LibraryTempDirectory, "0123.partial"), Bytes(10, 9));
        File.WriteAllBytes(Path.Combine(Paths.LibraryTempDirectory, "4567.partial"), Bytes(10, 10));
        File.WriteAllBytes(Path.Combine(Paths.LibraryTempDirectory, "not-ours.txt"), Bytes(10, 11));

        var removed = library.ReconcileTemporaryFiles();

        Assert.Equal(2, removed);
        Assert.Equal(new[] { "not-ours.txt" }, Directory.GetFiles(Paths.LibraryTempDirectory).Select(Path.GetFileName));
        Assert.Equal(ArchiveIntegrity.Verified, library.Verify(kept));
    }
}
