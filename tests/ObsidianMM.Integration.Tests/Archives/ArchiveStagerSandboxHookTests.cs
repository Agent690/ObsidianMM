using System.IO.Compression;
using System.Text;
using ObsidianMM.Core.Archives;
using ObsidianMM.Infrastructure.Archives;
using ObsidianMM.Integration.Tests.Storage;

namespace ObsidianMM.Integration.Tests.Archives;

/// <summary>
/// The archive worker restricts itself (low integrity) at the hook: after it has taken the staging lock and lease, which
/// live in the staging root it can no longer write to once restricted, and before it reads a byte of the archive.
/// </summary>
public sealed class ArchiveStagerSandboxHookTests : StorageFixture
{
    private string Zip(string name)
    {
        var path = Path.Combine(Root, "downloads", name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        using var stream = zip.CreateEntry("Cool_P.pak").Open();
        stream.Write(Encoding.UTF8.GetBytes("pak"));
        return path;
    }

    [Fact]
    public async Task The_hook_runs_after_the_staging_lease_and_before_anything_is_unpacked()
    {
        var source = Zip("Cool.zip");
        string[]? stagedWhenRestricted = null;
        string[]? leasesWhenRestricted = null;
        var stager = new ArchiveStager(Paths, new NoOpScanner())
        {
            BeforeDecoding = stagingDirectory =>
            {
                stagedWhenRestricted = Directory.GetFiles(stagingDirectory, "*", SearchOption.AllDirectories).Select(Path.GetFileName).ToArray()!;
                leasesWhenRestricted = OperatingSystem.IsWindows() ? Directory.GetFiles(Paths.StagingDirectory, "*.lock") : [];
            },
        };

        var staging = await stager.StageAsync(source, CancellationToken.None);

        Assert.NotNull(stagedWhenRestricted);
        Assert.DoesNotContain(stagedWhenRestricted, n => n == "Cool_P.pak"); // Nothing from the archive yet: only ObsidianMM's marker.
        Assert.Contains(staging.Files, f => f.RelativePath == "Cool_P.pak");
        if (OperatingSystem.IsWindows())
        {
            Assert.Single(leasesWhenRestricted!); // The lease was taken before the restriction.
        }

        stager.Discard(staging);
    }

    [Fact]
    public async Task A_hook_that_refuses_stops_the_check_and_leaves_nothing()
    {
        var source = Zip("Refused.zip");
        var stager = new ArchiveStager(Paths, new NoOpScanner())
        {
            BeforeDecoding = _ => throw new ArchiveRejectedException(RejectReason.Unreadable, "ObsidianMM could not restrict its archive checker, so nothing was unpacked."),
        };

        var error = await Assert.ThrowsAsync<ArchiveRejectedException>(() => stager.StageAsync(source, CancellationToken.None));

        Assert.Equal("ObsidianMM could not restrict its archive checker, so nothing was unpacked.", error.Message);
        Assert.Empty(Directory.GetDirectories(Paths.StagingDirectory));
    }
}
