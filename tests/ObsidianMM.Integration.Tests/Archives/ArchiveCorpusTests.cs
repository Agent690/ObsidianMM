using System.Buffers.Binary;
using System.Diagnostics;
using System.IO.Compression;
using ObsidianMM.Core.Archives;
using ObsidianMM.Infrastructure.Archives;
using ObsidianMM.Integration.Tests.Storage;
using SharpCompress.Common;

namespace ObsidianMM.Integration.Tests.Archives;

/// <summary>
/// S03 (RISK-003): crafted archives that try to exhaust memory, time or disk. Every one is staged under a budget: what
/// the staging thread allocated (<see cref="GC.GetAllocatedBytesForCurrentThread"/>; staging runs synchronously with the
/// no-op scanner) and how long it took. The 7z corpus comes from <c>Corpus/make_7z_corpus.py</c>; the zip corpus is built
/// here. Temporary fixture folders only.
/// </summary>
public sealed class ArchiveCorpusTests : StorageFixture
{
    private const long MemoryBudget = 256L * 1024 * 1024;
    private static readonly TimeSpan TimeBudget = TimeSpan.FromSeconds(60);

    private string Save(string name, byte[] bytes)
    {
        var path = Path.Combine(Root, "Downloads", name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, bytes);
        return path;
    }

    private string SaveCorpus(string name) =>
        Save(name + ".7z", Convert.FromBase64String((string)typeof(ArchiveCorpus).GetField(name)!.GetRawConstantValue()!));

    private async Task<Outcome> Measure(string source, StagingLimits? limits = null)
    {
        var stager = new ArchiveStager(Paths, new NoOpScanner(), limits, _ => long.MaxValue / 2);
        var before = GC.GetAllocatedBytesForCurrentThread();
        var clock = Stopwatch.StartNew();
        StagingResult? result = null;
        ArchiveRejectedException? rejected = null;
        try
        {
            result = await stager.StageAsync(source, CancellationToken.None);
        }
        catch (ArchiveRejectedException ex)
        {
            rejected = ex;
        }

        var outcome = new Outcome(result, rejected, GC.GetAllocatedBytesForCurrentThread() - before, clock.Elapsed);
        Assert.True(outcome.Allocated < MemoryBudget, $"Staging allocated {outcome.Allocated / (1024 * 1024)} MiB (budget {MemoryBudget / (1024 * 1024)} MiB).");
        Assert.True(outcome.Elapsed < TimeBudget, $"Staging took {outcome.Elapsed.TotalSeconds:F1} s (budget {TimeBudget.TotalSeconds} s).");
        return outcome;
    }

    private void AssertNothingLeftInStaging()
    {
        if (Directory.Exists(Paths.StagingDirectory))
        {
            Assert.Empty(Directory.GetDirectories(Paths.StagingDirectory));
        }
    }

    // ───────────────────────────── 7z dictionary sizes ─────────────────────────────

    [Theory]
    [InlineData(nameof(ArchiveCorpus.Lzma2DataControl))]
    [InlineData(nameof(ArchiveCorpus.LzmaDataControl))]
    [InlineData(nameof(ArchiveCorpus.Lzma2DataHugeDictionary))]   // 1.5 GiB declared for the file data
    [InlineData(nameof(ArchiveCorpus.Lzma2HeaderHugeDictionary))] // 1.5 GiB declared for the header, read while opening
    public async Task A_7z_is_staged_within_budget_whatever_LZMA2_dictionary_it_declares(string corpus)
    {
        var outcome = await Measure(SaveCorpus(corpus));

        Assert.Null(outcome.Rejected);
        var file = Assert.Single(outcome.Result!.Files);
        Assert.Equal(@"Mods\Corpus_P.pak", file.RelativePath);
        Assert.Equal(ArchiveCorpus.ContentSha256, file.Sha256);
    }

    [Theory]
    [InlineData(nameof(ArchiveCorpus.LzmaDataHugeDictionary))]   // refused when the file is extracted
    [InlineData(nameof(ArchiveCorpus.LzmaHeaderHugeDictionary))] // refused while the archive is opened
    public async Task A_7z_asking_for_a_huge_LZMA_dictionary_is_refused_and_says_why(string corpus)
    {
        var outcome = await Measure(SaveCorpus(corpus));

        Assert.NotNull(outcome.Rejected);
        Assert.Equal(RejectReason.TooMuchMemory, outcome.Rejected.Reason);
        Assert.Contains("memory", outcome.Rejected.Message, StringComparison.OrdinalIgnoreCase);
        AssertNothingLeftInStaging();
    }

    [Fact]
    public async Task ObsidianMM_keeps_its_own_decoder_memory_limits_even_if_something_else_raised_them()
    {
        var (lzma, lzma2) = (DictionarySizeLimits.Lzma, DictionarySizeLimits.Lzma2);
        try
        {
            DictionarySizeLimits.Lzma = 2L * 1024 * 1024 * 1024; // as another component (or a library upgrade) might
            DictionarySizeLimits.Lzma2 = 2L * 1024 * 1024 * 1024;

            var outcome = await Measure(SaveCorpus(nameof(ArchiveCorpus.LzmaDataHugeDictionary)));

            Assert.Equal(RejectReason.TooMuchMemory, outcome.Rejected?.Reason);
            Assert.Equal(ArchiveStager.MaxDecoderMemoryBytes, DictionarySizeLimits.Lzma);
            Assert.Equal(ArchiveStager.MaxDecoderMemoryBytes, DictionarySizeLimits.Lzma2);
        }
        finally
        {
            (DictionarySizeLimits.Lzma, DictionarySizeLimits.Lzma2) = (lzma, lzma2);
        }
    }

    // ───────────────────────────── zip structure attacks ─────────────────────────────

    [Fact]
    public async Task Deeply_nested_folders_are_refused_before_anything_is_written()
    {
        var path = Path.Combine(Root, "Downloads", "deep.zip");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using (var zip = ZipFile.Open(path, ZipArchiveMode.Create))
        {
            zip.CreateEntry(string.Join('/', Enumerable.Repeat("d", 200)) + "/x.pak");
        }

        var outcome = await Measure(path);

        Assert.Equal(RejectReason.UnsafePath, outcome.Rejected?.Reason);
        AssertNothingLeftInStaging();
    }

    [Fact]
    public async Task A_hundred_thousand_empty_entries_are_refused_within_budget()
    {
        var path = Path.Combine(Root, "Downloads", "many.zip");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using (var zip = ZipFile.Open(path, ZipArchiveMode.Create))
        {
            for (var i = 0; i < 100_000; i++)
            {
                zip.CreateEntry($"e/{i}.txt", CompressionLevel.NoCompression);
            }
        }

        var outcome = await Measure(path);

        Assert.Equal(RejectReason.TooManyEntries, outcome.Rejected?.Reason);
        AssertNothingLeftInStaging();
    }

    [Fact]
    public async Task Overlapping_entries_that_reuse_one_compressed_block_are_refused()
    {
        // One 8 MB file of zeros (a few KB compressed), listed 64 times in the central directory: 512 MB from one block.
        var bytes = OverlappingZip(copies: 64, size: 8 * 1024 * 1024);
        var limits = new StagingLimits { MaxTotalBytes = 64L * 1024 * 1024, MaxEntryBytes = 16L * 1024 * 1024 };

        var outcome = await Measure(Save("overlap.zip", bytes), limits);

        Assert.NotNull(outcome.Rejected);
        Assert.Contains(outcome.Rejected.Reason, new[] { RejectReason.ExpandedTooLarge, RejectReason.Inconsistent, RejectReason.Unreadable });
        AssertNothingLeftInStaging();
    }

    [Fact]
    public async Task An_entry_that_lies_about_its_size_never_writes_past_the_limits()
    {
        // 8 MB of zeros whose headers claim 100 bytes.
        var bytes = LyingZip(size: 8 * 1024 * 1024, claimed: 100);
        var limits = new StagingLimits { MaxTotalBytes = 2L * 1024 * 1024, MaxEntryBytes = 1024 * 1024 };

        var outcome = await Measure(Save("liar.zip", bytes), limits);

        if (outcome.Rejected is null)
        {
            Assert.All(outcome.Result!.Files, f => Assert.True(f.SizeBytes <= limits.MaxEntryBytes));
            Assert.All(Directory.EnumerateFiles(outcome.Result.Directory, "*", SearchOption.AllDirectories),
                f => Assert.True(new FileInfo(f).Length <= limits.MaxEntryBytes));
        }
        else
        {
            AssertNothingLeftInStaging();
        }
    }

    private static byte[] SingleEntryZip(string name, int size)
    {
        using var memory = new MemoryStream();
        using (var zip = new ZipArchive(memory, ZipArchiveMode.Create, leaveOpen: true))
        {
            using var stream = zip.CreateEntry(name, CompressionLevel.Optimal).Open();
            stream.Write(new byte[size]);
        }

        return memory.ToArray();
    }

    private static (int CdOffset, int CdSize) EndOfCentralDirectory(byte[] zip)
    {
        var eocd = zip.Length - 22; // no archive comment
        Assert.Equal(0x06054b50u, BinaryPrimitives.ReadUInt32LittleEndian(zip.AsSpan(eocd)));
        return ((int)BinaryPrimitives.ReadUInt32LittleEndian(zip.AsSpan(eocd + 16)), (int)BinaryPrimitives.ReadUInt32LittleEndian(zip.AsSpan(eocd + 12)));
    }

    private static byte[] OverlappingZip(int copies, int size)
    {
        var zip = SingleEntryZip("aaaaaaaa.pak", size);
        var (cdOffset, cdSize) = EndOfCentralDirectory(zip);
        var record = zip.AsSpan(cdOffset, cdSize).ToArray();
        using var output = new MemoryStream();
        output.Write(zip, 0, cdOffset);
        for (var i = 0; i < copies; i++)
        {
            var copy = (byte[])record.Clone();
            System.Text.Encoding.ASCII.GetBytes($"a{i:D7}.pak").CopyTo(copy, 46); // same name length, same local header
            output.Write(copy);
        }

        var eocd = zip.AsSpan(zip.Length - 22).ToArray();
        BinaryPrimitives.WriteUInt16LittleEndian(eocd.AsSpan(8), (ushort)copies);
        BinaryPrimitives.WriteUInt16LittleEndian(eocd.AsSpan(10), (ushort)copies);
        BinaryPrimitives.WriteUInt32LittleEndian(eocd.AsSpan(12), (uint)(record.Length * copies));
        output.Write(eocd);
        return output.ToArray();
    }

    private static byte[] LyingZip(int size, uint claimed)
    {
        var zip = SingleEntryZip("liar.pak", size);
        var (cdOffset, _) = EndOfCentralDirectory(zip);
        BinaryPrimitives.WriteUInt32LittleEndian(zip.AsSpan(22), claimed);           // local header: uncompressed size
        BinaryPrimitives.WriteUInt32LittleEndian(zip.AsSpan(cdOffset + 24), claimed); // central directory: uncompressed size
        return zip;
    }

    private sealed record Outcome(StagingResult? Result, ArchiveRejectedException? Rejected, long Allocated, TimeSpan Elapsed);
}
