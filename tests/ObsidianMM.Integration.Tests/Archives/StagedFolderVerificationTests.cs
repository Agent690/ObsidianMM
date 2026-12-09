using System.Security.Cryptography;
using System.Text;
using ObsidianMM.Core.Archives;
using ObsidianMM.Infrastructure.Archives;
using ObsidianMM.Integration.Tests.Storage;

namespace ObsidianMM.Integration.Tests.Archives;

/// <summary>
/// The main process trusts the archive worker's report only where it matches the staging folder on disk.
/// The fake worker in these tests plays a compromised or buggy parser that reports the wrong files, labels or hashes.
/// </summary>
public sealed class StagedFolderVerificationTests : StorageFixture
{
    private ArchiveStager Stager(Func<string, List<StagedFile>> worker) =>
        new(Paths, new NoOpScanner(), freeSpaceProbe: _ => long.MaxValue / 2, extract: (request, _) =>
        {
            var stagingDir = Path.Combine(Paths.StagingDirectory, request.StagingId);
            return Task.FromResult(new ArchiveExtraction(ArchiveFormat.Zip, worker(stagingDir), []));
        });

    private string Source()
    {
        var path = Path.Combine(Root, "Downloads", "mod.zip");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, Encoding.UTF8.GetBytes("archive bytes"));
        return path;
    }

    private static string Sha(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    private void AssertNothingLeftInStaging()
    {
        if (Directory.Exists(Paths.StagingDirectory))
        {
            Assert.Empty(Directory.GetDirectories(Paths.StagingDirectory));
        }
    }

    [Fact]
    public async Task A_dll_the_worker_labels_as_data_is_still_treated_as_game_loaded_code()
    {
        var bytes = Encoding.UTF8.GetBytes("not really a dll");
        var stager = Stager(stagingDir =>
        {
            File.WriteAllBytes(Path.Combine(stagingDir, "Plugin.dll"), bytes);
            return [new StagedFile("Plugin.dll", bytes.Length, Sha(bytes), FileRisk.Data)];
        });

        var result = await stager.StageAsync(Source(), CancellationToken.None);

        var file = Assert.Single(result.Files);
        Assert.Equal(FileRisk.GameLoadedCode, file.Risk);
        Assert.True(result.ContainsGameLoadedCode);
    }

    [Fact]
    public async Task A_file_the_worker_reports_that_is_not_on_disk_refuses_the_archive()
    {
        var stager = Stager(_ => [new StagedFile("Ghost.pak", 4, Sha(Encoding.UTF8.GetBytes("data")), FileRisk.Data)]);

        var ex = await Assert.ThrowsAsync<ArchiveRejectedException>(() => stager.StageAsync(Source(), CancellationToken.None));

        Assert.Equal(RejectReason.Inconsistent, ex.Reason);
        AssertNothingLeftInStaging();
    }

    [Fact]
    public async Task A_file_on_disk_the_worker_did_not_report_refuses_the_archive()
    {
        var stager = Stager(stagingDir =>
        {
            File.WriteAllText(Path.Combine(stagingDir, "Hidden.dll"), "unreported");
            return [];
        });

        var ex = await Assert.ThrowsAsync<ArchiveRejectedException>(() => stager.StageAsync(Source(), CancellationToken.None));

        Assert.Equal(RejectReason.Inconsistent, ex.Reason);
        AssertNothingLeftInStaging();
    }

    [Fact]
    public async Task A_wrong_hash_from_the_worker_is_replaced_with_the_hash_of_the_file_on_disk()
    {
        var bytes = Encoding.UTF8.GetBytes("texture data");
        var stager = Stager(stagingDir =>
        {
            File.WriteAllBytes(Path.Combine(stagingDir, "Texture.pak"), bytes);
            return [new StagedFile("Texture.pak", bytes.Length, new string('0', 64), FileRisk.Data)];
        });

        var result = await stager.StageAsync(Source(), CancellationToken.None);

        Assert.Equal(Sha(bytes), Assert.Single(result.Files).Sha256);
    }

    [Fact]
    public async Task An_installer_the_worker_reports_as_data_refuses_the_archive()
    {
        var bytes = Encoding.UTF8.GetBytes("MZ");
        var stager = Stager(stagingDir =>
        {
            File.WriteAllBytes(Path.Combine(stagingDir, "setup.exe"), bytes);
            return [new StagedFile("setup.exe", bytes.Length, Sha(bytes), FileRisk.Data)];
        });

        var ex = await Assert.ThrowsAsync<ArchiveRejectedException>(() => stager.StageAsync(Source(), CancellationToken.None));

        Assert.Equal(RejectReason.Inconsistent, ex.Reason);
        AssertNothingLeftInStaging();
    }
}
