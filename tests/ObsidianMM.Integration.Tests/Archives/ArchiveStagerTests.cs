using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using ObsidianMM.Core.Archives;
using ObsidianMM.Infrastructure.Archives;
using ObsidianMM.Integration.Tests.Storage;

namespace ObsidianMM.Integration.Tests.Archives;

public sealed class ArchiveStagerTests : StorageFixture
{
    /// <summary>A tiny 7z archive made with py7zr: Mods/ExampleMod_P.pak (19 bytes) and Readme.txt (37 bytes).</summary>
    private const string SevenZipFixture =
        "N3q8ryccAAQBVEmHxwAAAAAAAAAWAAAAAAAAAIXSVe4BADdmaXh0dXJlIHBhayBjb250ZW50UmVhZG1lIGZvciBhIHN5bnRoZXRpYyB0ZXN0IGFyY2hpdmUuCgDgAJoAg10AAIEzB64P0bZyEKCKabC54UquoYjvQYSvpM8EG9dJVjQGwKFvI4mtDZa1PpUitcj9AQmgTClwmApfO3KnxFsNrepfae2TWNxDF4au4QwJPPmMELTDqjNffiZrj4ibpWEV1rnnaR75VRN5hmli3dvErnriypLIIMNNCIkGdMnKyr0AAAAAFwY8AQmAiwAHCwEAASEhARgMgJsAAA==";

    private ArchiveStager CreateStager(StagingLimits? limits = null, IMalwareScanner? scanner = null, Func<string, long>? freeSpace = null) =>
        new(Paths, scanner ?? new NoOpScanner(), limits, freeSpace ?? (_ => long.MaxValue / 2));

    private string Zip(string name, params (string Entry, byte[] Data)[] entries) => Zip(name, entries, null);

    private string Zip(string name, (string Entry, byte[] Data)[] entries, Action<ZipArchiveEntry, int>? configure)
    {
        var path = Path.Combine(Root, "Downloads", name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        for (var i = 0; i < entries.Length; i++)
        {
            var entry = zip.CreateEntry(entries[i].Entry, CompressionLevel.Optimal);
            configure?.Invoke(entry, i);
            using var s = entry.Open();
            s.Write(entries[i].Data);
        }

        return path;
    }

    private static byte[] Text(string s) => Encoding.UTF8.GetBytes(s);

    private void AssertNothingLeftInStaging()
    {
        if (Directory.Exists(Paths.StagingDirectory))
        {
            Assert.Empty(Directory.GetDirectories(Paths.StagingDirectory));
        }
    }

    [Fact]
    public async Task Extraction_deadline_cancels_the_worker_and_cleans_staging()
    {
        var source = Zip("timeout.zip", ("fixture.pak", Text("fixture")));
        var workerStopped = false;
        var stager = new ArchiveStager(Paths, new NoOpScanner(), StagingLimits.Default with { MaxDuration = TimeSpan.FromMilliseconds(50) },
            extract: async (_, cancellationToken) =>
            {
                try
                {
                    await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
                    throw new InvalidOperationException("The worker should have been cancelled.");
                }
                finally
                {
                    workerStopped = true;
                }
            });

        var error = await Assert.ThrowsAsync<ArchiveRejectedException>(() => stager.StageAsync(source, CancellationToken.None));

        Assert.Equal(RejectReason.TimedOut, error.Reason);
        Assert.True(workerStopped);
        AssertNothingLeftInStaging();
    }

    [Fact]
    public async Task Zip_is_staged_with_hashes_risks_and_blocked_files_excluded()
    {
        var pak = new byte[50_000];
        new Random(1).NextBytes(pak);
        var source = Zip("good.zip",
            ("Cool/b1/Content/Paks/~mods/Cool_P.pak", pak),
            ("Cool/Readme.txt", Text("readme")),
            ("Cool/ue4ss/main.lua", Text("-- lua")),
            ("Cool/Install.exe", Text("MZ fake")),
            ("Cool/fix.bat", Text("del *")));

        var result = await CreateStager().StageAsync(source, CancellationToken.None);

        Assert.Equal(ArchiveFormat.Zip, result.Format);
        Assert.Equal(3, result.Files.Count);
        Assert.Equal(2, result.Excluded.Count);
        Assert.True(result.ContainsGameLoadedCode);

        var staged = result.Files.Single(f => f.RelativePath.EndsWith("Cool_P.pak", StringComparison.Ordinal));
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(pak)), staged.Sha256);
        Assert.Equal(pak, File.ReadAllBytes(Path.Combine(result.Directory, staged.RelativePath.Replace('\\', Path.DirectorySeparatorChar))));
        Assert.False(File.Exists(Path.Combine(result.Directory, "Cool", "Install.exe")));
        Assert.Equal(ScanVerdict.NotChecked, result.Scan.Verdict);
        Assert.True(PathIsInside(Paths.StagingDirectory, result.Directory));
    }

    [Fact]
    public async Task SevenZip_is_staged()
    {
        var source = Path.Combine(Root, "Downloads", "fixture.7z");
        Directory.CreateDirectory(Path.GetDirectoryName(source)!);
        File.WriteAllBytes(source, Convert.FromBase64String(SevenZipFixture));

        var result = await CreateStager().StageAsync(source, CancellationToken.None);

        Assert.Equal(ArchiveFormat.SevenZip, result.Format);
        Assert.Equal(new[] { @"Mods\ExampleMod_P.pak", "Readme.txt" }, result.Files.Select(f => f.RelativePath).Order(StringComparer.Ordinal));
        Assert.Equal(19 + 37, result.TotalBytes);
    }

    [Fact]
    public async Task Loose_pak_is_staged_as_a_single_file()
    {
        var source = Path.Combine(Root, "Downloads", "Single_P.pak");
        Directory.CreateDirectory(Path.GetDirectoryName(source)!);
        File.WriteAllBytes(source, [1, 2, 3, 4]);

        var result = await CreateStager().StageAsync(source, CancellationToken.None);

        Assert.Equal(ArchiveFormat.LoosePak, result.Format);
        Assert.Equal("Single_P.pak", Assert.Single(result.Files).RelativePath);
    }

    [Theory]
    [InlineData("../../evil.dll")]
    [InlineData("Mod/../../../evil.dll")]
    [InlineData("/abs/evil.pak")]
    [InlineData("C:/Windows/evil.pak")]
    [InlineData("Mod/con.pak")]
    [InlineData("Mod/file.pak:stream")]
    [InlineData("Mod/trailing.pak.")]
    public async Task Unsafe_entry_names_reject_the_whole_archive(string badName)
    {
        var source = Zip("bad.zip", ("Mod/ok.pak", Text("ok")), (badName, Text("bad")));

        var ex = await Assert.ThrowsAsync<ArchiveRejectedException>(() => CreateStager().StageAsync(source, CancellationToken.None));

        Assert.Equal(RejectReason.UnsafePath, ex.Reason);
        AssertNothingLeftInStaging();
        Assert.False(File.Exists(Path.Combine(Root, "evil.dll")));
    }

    [Fact]
    public async Task Case_only_duplicates_are_rejected()
    {
        var source = Zip("dup.zip", ("Mod/Cool.pak", Text("a")), ("mod/COOL.PAK", Text("b")));

        var ex = await Assert.ThrowsAsync<ArchiveRejectedException>(() => CreateStager().StageAsync(source, CancellationToken.None));
        Assert.Equal(RejectReason.NameCollision, ex.Reason);
        AssertNothingLeftInStaging();
    }

    [Fact]
    public async Task Unicode_lookalike_duplicates_are_rejected()
    {
        var source = Zip("uni.zip", ("Mod/caf\u00E9.pak", Text("a")), ("Mod/cafe\u0301.pak", Text("b")));

        var ex = await Assert.ThrowsAsync<ArchiveRejectedException>(() => CreateStager().StageAsync(source, CancellationToken.None));
        Assert.Equal(RejectReason.NameCollision, ex.Reason);
    }

    [Fact]
    public async Task File_and_folder_with_the_same_name_are_rejected()
    {
        var source = Zip("clash.zip", ("Mod/data", Text("a file")), ("Mod/data/inner.pak", Text("b")));

        var ex = await Assert.ThrowsAsync<ArchiveRejectedException>(() => CreateStager().StageAsync(source, CancellationToken.None));
        Assert.Equal(RejectReason.NameCollision, ex.Reason);
    }

    [Fact]
    public async Task Symlink_entries_are_rejected()
    {
        // Unix symlink: file type 0xA000 in the high 16 bits of the external attributes.
        var source = Zip("link.zip", [("Mod/ok.pak", Text("ok")), ("Mod/link", Text("/etc/passwd"))],
            (entry, i) => { if (i == 1) { entry.ExternalAttributes = unchecked((int)(0xA1FFu << 16)); } });

        var ex = await Assert.ThrowsAsync<ArchiveRejectedException>(() => CreateStager().StageAsync(source, CancellationToken.None));
        Assert.Equal(RejectReason.LinkEntry, ex.Reason);
    }

    [Fact]
    public async Task Windows_reparse_point_entries_are_rejected()
    {
        var source = Zip("reparse.zip", [("Mod/junction", Text("x"))],
            (entry, _) => entry.ExternalAttributes = 0x400);

        var ex = await Assert.ThrowsAsync<ArchiveRejectedException>(() => CreateStager().StageAsync(source, CancellationToken.None));
        Assert.Equal(RejectReason.LinkEntry, ex.Reason);
    }

    [Fact]
    public async Task Too_many_entries_are_rejected_before_extraction()
    {
        var entries = Enumerable.Range(0, 30).Select(i => ($"Mod/f{i}.txt", Text("x"))).ToArray();
        var source = Zip("many.zip", entries);

        var ex = await Assert.ThrowsAsync<ArchiveRejectedException>(() =>
            CreateStager(new StagingLimits { MaxEntries = 20 }).StageAsync(source, CancellationToken.None));
        Assert.Equal(RejectReason.TooManyEntries, ex.Reason);
        AssertNothingLeftInStaging();
    }

    [Fact]
    public async Task Archive_bomb_is_stopped_by_the_total_size_limit()
    {
        // 3 MB of zeros compresses to a few KB.
        var source = Zip("bomb.zip", ("Mod/a.pak", new byte[3_000_000]), ("Mod/b.pak", new byte[3_000_000]));
        var limits = new StagingLimits { MaxTotalBytes = 4_000_000, MaxEntryBytes = 10_000_000 };

        var ex = await Assert.ThrowsAsync<ArchiveRejectedException>(() => CreateStager(limits).StageAsync(source, CancellationToken.None));

        Assert.Equal(RejectReason.ExpandedTooLarge, ex.Reason);
        AssertNothingLeftInStaging();
    }

    [Fact]
    public async Task Single_oversized_file_is_rejected()
    {
        var source = Zip("big.zip", ("Mod/huge.pak", new byte[2_000_000]));

        var ex = await Assert.ThrowsAsync<ArchiveRejectedException>(() =>
            CreateStager(new StagingLimits { MaxEntryBytes = 1_000_000 }).StageAsync(source, CancellationToken.None));
        Assert.Equal(RejectReason.ExpandedTooLarge, ex.Reason);
    }

    [Fact]
    public async Task Low_disk_space_is_refused_before_writing()
    {
        var source = Zip("space.zip", ("Mod/a.pak", new byte[100_000]));

        var ex = await Assert.ThrowsAsync<ArchiveRejectedException>(() =>
            CreateStager(freeSpace: _ => 100 * 1024 * 1024).StageAsync(source, CancellationToken.None));
        Assert.Equal(RejectReason.InsufficientSpace, ex.Reason);
        AssertNothingLeftInStaging();
    }

    [Fact]
    public async Task Time_limit_stops_extraction()
    {
        var source = Zip("slow.zip", ("Mod/a.pak", new byte[600_000]));

        var ex = await Assert.ThrowsAsync<ArchiveRejectedException>(() =>
            CreateStager(new StagingLimits { MaxDuration = TimeSpan.Zero }).StageAsync(source, CancellationToken.None));
        Assert.Equal(RejectReason.TimedOut, ex.Reason);
        AssertNothingLeftInStaging();
    }

    [Fact]
    public async Task Cancellation_removes_the_staging_folder()
    {
        var source = Zip("cancel.zip", ("Mod/a.pak", new byte[600_000]));
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => CreateStager().StageAsync(source, cts.Token));
        AssertNothingLeftInStaging();
    }

    [Theory]
    [InlineData("notes.zip", "this is plain text, not a zip")]
    [InlineData("tool.rar", "MZ\u0090\u0000 pretend executable")]
    [InlineData("mod.tar", "ustar")]
    public async Task Content_not_extension_decides_the_format(string name, string content)
    {
        var source = Path.Combine(Root, "Downloads", name);
        Directory.CreateDirectory(Path.GetDirectoryName(source)!);
        File.WriteAllText(source, content);

        var ex = await Assert.ThrowsAsync<ArchiveRejectedException>(() => CreateStager().StageAsync(source, CancellationToken.None));
        Assert.Equal(RejectReason.UnsupportedFormat, ex.Reason);
    }

    [Fact]
    public async Task Damaged_zip_is_rejected_cleanly()
    {
        var source = Path.Combine(Root, "Downloads", "damaged.zip");
        Directory.CreateDirectory(Path.GetDirectoryName(source)!);
        File.WriteAllBytes(source, [.. "PK\u0003\u0004"u8.ToArray(), .. new byte[200]]);

        var ex = await Assert.ThrowsAsync<ArchiveRejectedException>(() => CreateStager().StageAsync(source, CancellationToken.None));
        Assert.Contains(ex.Reason, new[] { RejectReason.Unreadable, RejectReason.UnsafePath, RejectReason.Inconsistent });
        AssertNothingLeftInStaging();
    }

    [Fact]
    public async Task Detected_threat_deletes_everything()
    {
        var source = Zip("infected.zip", ("Mod/a.pak", Text("x")));

        var ex = await Assert.ThrowsAsync<ArchiveRejectedException>(() =>
            CreateStager(scanner: new FixedScanner(ScanVerdict.ThreatDetected)).StageAsync(source, CancellationToken.None));

        Assert.Equal(RejectReason.MalwareDetected, ex.Reason);
        AssertNothingLeftInStaging();
    }

    [Theory]
    [InlineData(ScanVerdict.Unavailable)]
    [InlineData(ScanVerdict.Failed)]
    public async Task Unavailable_or_failed_scan_is_reported_not_hidden(ScanVerdict verdict)
    {
        var source = Zip("unscanned.zip", ("Mod/a.pak", Text("x")));

        var result = await CreateStager(scanner: new FixedScanner(verdict)).StageAsync(source, CancellationToken.None);

        Assert.Equal(verdict, result.Scan.Verdict);
        Assert.False(result.Scan.AllowsAutomation);
    }

    [Fact]
    public async Task A_worker_timeout_preserves_owned_staging_for_later_cleanup()
    {
        var source = Zip("timeout.zip", ("fixture.pak", Text("fixture")));
        var stager = new ArchiveStager(Paths, new NoOpScanner(), extract: (_, _) =>
            throw new ArchiveRejectedException(RejectReason.TimedOut, "The worker may still be using staging.") { StagingInUse = true });

        await Assert.ThrowsAsync<ArchiveRejectedException>(() => stager.StageAsync(source, CancellationToken.None));

        Assert.Single(Directory.GetDirectories(Paths.StagingDirectory));
        Assert.Equal(1, stager.ReconcileAbandoned());
        AssertNothingLeftInStaging();
    }

    [Fact]
    public void Staging_mutex_uses_the_local_namespace()
    {
        var prefix = OperatingSystem.IsWindows() ? @"Local\" : "";
        Assert.Equal(prefix + "ObsidianMM.ArchiveStaging.fixture", ArchiveStager.StagingMutexName("FIXTURE"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task An_unavailable_staging_mutex_refuses_extraction_and_keeps_the_folder(bool accessDenied)
    {
        var source = Zip("lock-unavailable.zip", ("fixture.pak", Text("fixture")));
        var stager = new ArchiveStager(Paths, new NoOpScanner())
        {
            StagingMutexFactory = _ => throw (accessDenied
                ? new UnauthorizedAccessException("Fixture lock error.")
                : new WaitHandleCannotBeOpenedException("Fixture lock error.")),
        };

        var refusal = await Assert.ThrowsAsync<ArchiveRejectedException>(() => stager.StageAsync(source, CancellationToken.None));

        Assert.Equal(RejectReason.Unreadable, refusal.Reason);
        Assert.True(refusal.StagingInUse);
        var staging = Assert.Single(Directory.GetDirectories(Paths.StagingDirectory));
        Assert.Single(Directory.GetFiles(staging));
        Assert.Equal(0, stager.ReconcileAbandoned());
        Assert.Equal(1, CreateStager().ReconcileAbandoned());
    }

    [Fact]
    public async Task Startup_cleanup_keeps_staging_when_the_windows_file_lease_is_held()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var source = Zip("staging-lease.zip", ("fixture.pak", Text("fixture")));
        var stager = CreateStager();
        var staging = await stager.StageAsync(source, CancellationToken.None);

        // A file lease can be held independently of the current session's mutex.
        var leasePath = Path.Combine(Paths.StagingDirectory, staging.StagingId + ".lock");
        using (File.Open(leasePath, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
        {
            Assert.Equal(0, stager.ReconcileAbandoned());
            Assert.True(Directory.Exists(staging.Directory));
        }

        File.Delete(leasePath);
        Assert.Equal(1, stager.ReconcileAbandoned());
    }

    [Fact]
    public async Task Restart_cleanup_skips_a_folder_while_extraction_holds_it()
    {
        var source = Zip("active.zip", ("fixture.pak", Text("fixture")));
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var continueExtraction = new ManualResetEventSlim();
        var extractor = CreateStager(freeSpace: _ =>
        {
            entered.TrySetResult();
            if (!continueExtraction.Wait(TimeSpan.FromSeconds(15)))
            {
                throw new TimeoutException("The fixture did not release extraction.");
            }

            return long.MaxValue / 2;
        });
        var stager = new ArchiveStager(Paths, new NoOpScanner(),
            extract: (request, token) => Task.Run(() => extractor.Extract(request, token), token));
        var staging = stager.StageAsync(source, CancellationToken.None);
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(10));

            Assert.Equal(0, stager.ReconcileAbandoned());
            Assert.Single(Directory.GetDirectories(Paths.StagingDirectory));
        }
        finally
        {
            continueExtraction.Set();
            await staging;
        }

        Assert.Equal(1, stager.ReconcileAbandoned());
        AssertNothingLeftInStaging();
    }

    [Fact]
    public async Task Discard_and_restart_cleanup_remove_only_owned_folders()
    {
        var stager = CreateStager();
        var a = await stager.StageAsync(Zip("a.zip", ("Mod/a.pak", Text("a"))), CancellationToken.None);
        var b = await stager.StageAsync(Zip("b.zip", ("Mod/b.pak", Text("b"))), CancellationToken.None);
        var foreign = Path.Combine(Paths.StagingDirectory, "not-ours");
        Directory.CreateDirectory(foreign);

        stager.Discard(a);
        Assert.False(Directory.Exists(a.Directory));

        var removed = stager.ReconcileAbandoned();

        Assert.Equal(1, removed);
        Assert.False(Directory.Exists(b.Directory));
        Assert.True(Directory.Exists(foreign));
    }

    [Fact]
    public async Task Discard_refuses_folders_outside_staging()
    {
        var outside = Path.Combine(Root, "Precious");
        Directory.CreateDirectory(outside);
        File.WriteAllText(Path.Combine(outside, ArchiveStager.MarkerFileName), "fake marker");
        var fake = new StagingResult("x", outside, ArchiveFormat.Zip, [], [], ScanReport.NotChecked(""));

        CreateStager().Discard(fake);

        Assert.True(Directory.Exists(outside));
        await Task.CompletedTask;
    }

    [Fact]
    public async Task Reserved_marker_name_inside_the_archive_is_rejected()
    {
        var source = Zip("marker.zip", (ArchiveStager.MarkerFileName, Text("x")));

        var ex = await Assert.ThrowsAsync<ArchiveRejectedException>(() => CreateStager().StageAsync(source, CancellationToken.None));
        Assert.Equal(RejectReason.UnsafePath, ex.Reason);
    }

    [Fact]
    public async Task Original_archive_is_never_modified()
    {
        var source = Zip("keep.zip", ("Mod/a.pak", Text("a")), ("Mod/x.exe", Text("b")));
        var before = File.ReadAllBytes(source);

        await CreateStager().StageAsync(source, CancellationToken.None);

        Assert.Equal(before, File.ReadAllBytes(source));
    }

    private static bool PathIsInside(string root, string path) => ObsidianMM.Core.Storage.PathRules.IsSameOrInside(root, path);

    private sealed class FixedScanner(ScanVerdict verdict) : IMalwareScanner
    {
        public string Name => "fixed";

        public Task<ScanReport> ScanAsync(string path, CancellationToken cancellationToken) =>
            Task.FromResult(new ScanReport(verdict, Name, "test", DateTimeOffset.UtcNow));
    }
}

public class DefenderScannerTests
{
    [Fact]
    public void Only_exit_code_zero_means_no_threats()
    {
        Assert.Equal(ScanVerdict.NoThreatsDetected, DefenderScanner.Interpret(0, "Scan finished. Scanning C:\\x found no threats.").Verdict);
        Assert.Equal(ScanVerdict.Failed, DefenderScanner.Interpret(2, "Scan starting...\nCmdTool: Failed with hr = 0x80508023").Verdict);
        Assert.Equal(ScanVerdict.Failed, DefenderScanner.Interpret(2, "").Verdict);
        Assert.Equal(ScanVerdict.ThreatDetected, DefenderScanner.Interpret(2, "Scanning C:\\x found 1 threats.\nThreat information: ...").Verdict);
        Assert.Equal(ScanVerdict.Failed, DefenderScanner.Interpret(2, "found no threats").Verdict); // contradictory: not trusted as clean
    }

    [Fact]
    public async Task Missing_defender_is_reported_unavailable()
    {
        var scanner = new DefenderScanner(locator: () => null);
        var report = await scanner.ScanAsync(Path.GetTempPath(), CancellationToken.None);
        Assert.Equal(ScanVerdict.Unavailable, report.Verdict);
    }

    [Fact]
    public async Task Real_defender_on_this_machine_returns_an_honest_verdict()
    {
        // Runs the real scanner on an empty temp folder. CI runners may have Defender disabled, so any honest
        // verdict is accepted; the point is that it never throws and never claims a threat in an empty folder.
        var dir = Path.Combine(Path.GetTempPath(), "ObsidianMM.Tests", "scan-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var report = await new DefenderScanner(TimeSpan.FromMinutes(3)).ScanAsync(dir, CancellationToken.None);
            Assert.NotEqual(ScanVerdict.ThreatDetected, report.Verdict);
            Console.WriteLine($"DEFENDER-SMOKE {report.Verdict}: {report.Detail}");
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}
