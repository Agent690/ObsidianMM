using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ObsidianMM.Core.Classification;
using ObsidianMM.Core.Deployment;
using ObsidianMM.Core.Games;
using ObsidianMM.Core.Installation;
using ObsidianMM.Core.Storage;

namespace ObsidianMM.Deployment;

public sealed record VerificationPreview(IReadOnlyList<string> Lines, IReadOnlyList<string> Blockers)
{
    public bool CanRun => Blockers.Count == 0;
}

public sealed record VerificationStep(string Name, bool Passed, string Detail);

public sealed record VerificationReport(bool Passed, IReadOnlyList<VerificationStep> Steps, GameVerificationRecord? Record);

/// <summary>The verification check as the UI sees it. See <see cref="GameVerificationService"/>.</summary>
public interface IGameVerification
{
    VerificationStatus GetStatus(KnownInstallation installation);

    VerificationPreview Preview(KnownInstallation installation);

    Task<VerificationReport> RunAsync(KnownInstallation installation, CancellationToken cancellationToken);

    void ConfirmLoad(KnownInstallation installation);

    void Revoke(KnownInstallation installation);
}

/// <summary>
/// Phase 11 verification check for one installation, run only when the owner starts it. It backs up the mods folder,
/// writes one small text file there through the normal deployment pipeline (journal, ownership, hashes), removes it again
/// the same way, and proves every other file is byte-for-byte unchanged. Only then is the installation recorded as
/// verified, bound to a fingerprint of the current game build. Nothing outside the mods folder is touched.
/// </summary>
public sealed class GameVerificationService(
    DeploymentCoordinator coordinator,
    IContentLibrary library,
    IModRepository mods,
    IGameVerificationStore store,
    IGameRunningProbe probe,
    IGameBuildReader buildReader,
    StoragePaths paths,
    Func<string, GameProfile?> findProfile,
    Func<string, long>? freeSpace = null) : IGameVerification
{
    /// <summary>Name of the temporary registration used for the probe file. Leftovers from a crash are cleaned on the next run.</summary>
    public const string ProbeModName = "ObsidianMM verification probe";

    private readonly Func<string, long> _freeSpace = freeSpace ?? (path => new DriveInfo(Path.GetPathRoot(Path.GetFullPath(path))!).AvailableFreeSpace);

    public VerificationStatus GetStatus(KnownInstallation installation)
    {
        var profile = Profile(installation);
        var buildId = buildReader.ReadBuildId(profile, installation.RootPath) ?? installation.BuildId;
        var fingerprint = Fingerprint(profile, installation.RootPath, buildId);
        return GameVerificationRules.Evaluate(profile, store.GetActive(installation.Id), fingerprint) with { CurrentFingerprint = fingerprint };
    }

    /// <summary>
    /// Fingerprint of the game build: build ID (if known) plus size and timestamp of the game executable.
    /// Null if the executable is missing.
    /// </summary>
    public static string? Fingerprint(GameProfile profile, string gameRoot, string? buildId)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (profile.RequiredFiles.Count == 0)
        {
            return null;
        }

        var exe = new FileInfo(Path.Combine(gameRoot, SafeFiles.ToPlatform(profile.RequiredFiles[0])));
        return exe.Exists
            ? string.Create(CultureInfo.InvariantCulture, $"v1|{buildId ?? "-"}|{exe.Length}|{exe.LastWriteTimeUtc.Ticks}")
            : null;
    }

    public VerificationPreview Preview(KnownInstallation installation)
    {
        ArgumentNullException.ThrowIfNull(installation);
        var profile = Profile(installation);
        var blockers = new List<string>();
        var lines = new List<string>();

        blockers.AddRange(MissingGameFiles(profile, installation.RootPath));
        if (probe.IsRunning(installation.RootPath))
        {
            blockers.Add("Close the game first.");
        }

        var modsDir = ModsDirectory(profile, installation.RootPath);
        var (count, bytes, problem) = Measure(installation.RootPath, modsDir);
        if (problem is not null)
        {
            blockers.Add(problem);
        }

        if (_freeSpace(paths.BackupsDirectory) < bytes + (64L * 1024 * 1024))
        {
            blockers.Add("Not enough free disk space for the backup of the mods folder.");
        }

        var buildId = buildReader.ReadBuildId(profile, installation.RootPath) ?? installation.BuildId;
        lines.Add(buildId is null
            ? "Game build: no Steam build ID found; the game executable will be used to notice updates."
            : $"Game build: {buildId}.");
        lines.Add(count == 0
            ? $"Back up {profile.ModsRelativePath}: it is empty or does not exist yet."
            : string.Create(CultureInfo.CurrentCulture, $"Back up the {count} file(s) ({Size(bytes)}) in {profile.ModsRelativePath} to ObsidianMM's backup folder, and verify every copy."));
        lines.Add("Write one small text file into the mods folder through the normal install pipeline, verify it, then remove it again. The game ignores .txt files.");
        lines.Add("Check that every other file in the mods folder is byte-for-byte unchanged.");
        foreach (var folder in profile.Frameworks.Select(f => f.InstallRelativePath).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            lines.Add($"Frameworks: write one small text file into {folder} (next to the game executable) the same way, remove it again, and check that no existing file there changed. This allows frameworks such as "
                + string.Join(" and ", profile.Frameworks.Select(f => f.DisplayName)) + " later, each with your separate consent.");
        }

        lines.Add("No existing file is changed. Saves and game files are not touched.");
        return new VerificationPreview(lines, blockers);
    }

    public async Task<VerificationReport> RunAsync(KnownInstallation installation, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(installation);
        var profile = Profile(installation);
        var root = installation.RootPath;
        var modsDir = ModsDirectory(profile, root);
        var steps = new List<VerificationStep>();

        VerificationReport Fail(string name, string detail)
        {
            steps.Add(new VerificationStep(name, false, detail));
            return new VerificationReport(false, steps, null);
        }

        var missing = MissingGameFiles(profile, root).ToList();
        if (missing.Count > 0)
        {
            return Fail("Game files", string.Join(" ", missing));
        }

        steps.Add(new VerificationStep("Game files", true, "The game executable and Paks folder are present."));

        var buildId = buildReader.ReadBuildId(profile, root) ?? installation.BuildId;
        var fingerprint = Fingerprint(profile, root, buildId)!;
        steps.Add(new VerificationStep("Game build", true, buildId is null ? "No Steam build ID; the executable identifies this build." : $"Build {buildId}."));

        if (probe.IsRunning(root))
        {
            return Fail("Game closed", "Close the game first.");
        }

        steps.Add(new VerificationStep("Game closed", true, "The game is not running."));

        CleanLeftoverProbes(installation, profile);

        var (_, _, problem) = Measure(root, modsDir);
        if (problem is not null)
        {
            return Fail("Mods folder", problem);
        }

        var createdModsDir = !Directory.Exists(modsDir);
        Dictionary<string, string> before;
        string backupDir;
        try
        {
            before = Snapshot(modsDir);
            backupDir = await Task.Run(() => Backup(modsDir, before, cancellationToken), cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            return Fail("Backup", ex.Message);
        }

        steps.Add(new VerificationStep("Backup", true,
            string.Create(CultureInfo.CurrentCulture, $"{before.Count} file(s) copied and verified in {backupDir}.")));

        // Write test through the real pipeline, then clean-up test. Any failure removes the probe again.
        if (Probe(installation, profile, profile.ModsRelativePath) is { } probeError)
        {
            return Fail("Write and clean-up test", probeError);
        }

        steps.Add(new VerificationStep("Write test", true, "A test file was written, journaled, recorded and verified."));
        steps.Add(new VerificationStep("Clean-up test", true, "The test file was removed through the same pipeline."));

        if (createdModsDir && Directory.Exists(modsDir) && !Directory.EnumerateFileSystemEntries(modsDir).Any())
        {
            Directory.Delete(modsDir); // The pipeline created it for the test; it was not there before.
        }

        var after = Snapshot(modsDir);
        var changed = before.Where(kv => !after.TryGetValue(kv.Key, out var hash) || hash != kv.Value).Select(kv => kv.Key)
            .Concat(after.Keys.Where(k => !before.ContainsKey(k))).ToList();
        if (changed.Count > 0)
        {
            return Fail("Folder unchanged", "These files differ from before the check: " + string.Join(", ", changed.Take(10))
                + $". The backup is in {backupDir}.");
        }

        steps.Add(new VerificationStep("Folder unchanged", true, "Every file in the mods folder is exactly as before."));

        // Phase 15: the folder next to the game executable, where frameworks go. Nothing there is replaced: the test file
        // is new, and every existing file's size and time must be the same afterwards. The game's files are not hashed.
        var frameworkFolders = profile.Frameworks.Select(f => f.InstallRelativePath).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        foreach (var folder in frameworkFolders)
        {
            var full = Path.Combine(root, SafeFiles.ToPlatform(folder));
            Dictionary<string, (long, long)> listing;
            try
            {
                SafeFiles.EnsureNoLinksOnPath(root, full);
                listing = Listing(full);
            }
            catch (Exception ex) when (ex is DeploymentRefusedException or IOException or UnauthorizedAccessException or InvalidOperationException)
            {
                return Fail("Framework folder", ex.Message);
            }

            if (Probe(installation, profile, folder) is { } error)
            {
                return Fail("Framework folder", error);
            }

            var now = Listing(full);
            var differs = listing.Where(kv => !now.TryGetValue(kv.Key, out var v) || v != kv.Value).Select(kv => kv.Key)
                .Concat(now.Keys.Where(k => !listing.ContainsKey(k))).ToList();
            if (differs.Count > 0)
            {
                return Fail("Framework folder", "These files changed during the check: " + string.Join(", ", differs.Take(10)) + ".");
            }

            steps.Add(new VerificationStep("Framework folder", true,
                string.Create(CultureInfo.CurrentCulture, $"A test file was written to {folder} and removed again; its {listing.Count} existing file(s) are unchanged.")));
        }

        var record = store.Record(installation.Id, profile.AdapterId, fingerprint, buildId, backupDir, frameworksChecked: frameworkFolders.Count > 0);
        return new VerificationReport(true, steps, record);
    }

    public void ConfirmLoad(KnownInstallation installation)
    {
        ArgumentNullException.ThrowIfNull(installation);
        var status = GetStatus(installation);
        if (status.State != VerificationState.Verified || status.Record is null)
        {
            throw new InvalidOperationException("Run the verification check on the current game build first.");
        }

        store.ConfirmLoad(status.Record.Id);
    }

    public void Revoke(KnownInstallation installation)
    {
        ArgumentNullException.ThrowIfNull(installation);
        store.Revoke(installation.Id);
    }

    // ───────────────────────────── Helpers ─────────────────────────────

    private GameProfile Profile(KnownInstallation installation)
    {
        ArgumentNullException.ThrowIfNull(installation);
        return findProfile(installation.AdapterId)
            ?? throw new InvalidOperationException("This game is not supported by this version of ObsidianMM.");
    }

    private static string Size(long bytes) => bytes switch
    {
        < 1024 * 1024 => string.Create(CultureInfo.CurrentCulture, $"{Math.Max(1, bytes / 1024.0):0.#} KB"),
        < 1024L * 1024 * 1024 => string.Create(CultureInfo.CurrentCulture, $"{bytes / (1024.0 * 1024):0.#} MB"),
        _ => string.Create(CultureInfo.CurrentCulture, $"{bytes / (1024.0 * 1024 * 1024):0.##} GB"),
    };

    private static string ModsDirectory(GameProfile profile, string root) => Path.Combine(root, SafeFiles.ToPlatform(profile.ModsRelativePath));

    private static IEnumerable<string> MissingGameFiles(GameProfile profile, string root)
    {
        foreach (var file in profile.RequiredFiles.Where(f => !File.Exists(Path.Combine(root, SafeFiles.ToPlatform(f)))))
        {
            yield return $"Missing game file: {file}.";
        }

        foreach (var dir in profile.RequiredDirectories.Where(d => !Directory.Exists(Path.Combine(root, SafeFiles.ToPlatform(d)))))
        {
            yield return $"Missing game folder: {dir}.";
        }
    }

    /// <summary>Counts files and bytes under the mods folder and refuses links anywhere on the way.</summary>
    private static (int Count, long Bytes, string? Problem) Measure(string root, string modsDir)
    {
        try
        {
            var existing = modsDir;
            while (!Directory.Exists(existing) && Path.GetDirectoryName(existing) is { } parent && parent.Length >= root.Length)
            {
                existing = parent;
            }

            SafeFiles.EnsureNoLinksOnPath(root, existing);
            if (!Directory.Exists(modsDir))
            {
                return (0, 0, null);
            }

            var count = 0;
            long bytes = 0;
            foreach (var entry in new DirectoryInfo(modsDir).EnumerateFileSystemInfos("*", SearchOption.AllDirectories))
            {
                if (SafeFiles.IsLink(entry))
                {
                    return (0, 0, $"The mods folder contains a link ({entry.Name}). ObsidianMM will not work in it.");
                }

                if (entry is FileInfo file)
                {
                    count++;
                    bytes += file.Length;
                }
            }

            return (count, bytes, null);
        }
        catch (DeploymentRefusedException ex)
        {
            return (0, 0, ex.Message);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return (0, 0, "The mods folder could not be read: " + ex.Message);
        }
    }

    private static Dictionary<string, string> Snapshot(string modsDir)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!Directory.Exists(modsDir))
        {
            return result;
        }

        foreach (var file in Directory.EnumerateFiles(modsDir, "*", SearchOption.AllDirectories))
        {
            result[Path.GetRelativePath(modsDir, file)] = SafeFiles.Sha256OrNull(file)
                ?? throw new IOException($"{file} could not be read.");
        }

        return result;
    }

    private string Backup(string modsDir, Dictionary<string, string> files, CancellationToken cancellationToken)
    {
        var dir = Path.Combine(paths.BackupsDirectory,
            "verification-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + "-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(Path.Combine(dir, "files"));
        foreach (var (relative, hash) in files)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var destination = Path.Combine(dir, "files", relative);
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            SafeFiles.CopyVerified(Path.Combine(modsDir, relative), destination, hash);
        }

        var manifest = files.OrderBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase).Select(kv => new { path = kv.Key, sha256 = kv.Value });
        File.WriteAllText(Path.Combine(dir, "manifest.json"), JsonSerializer.Serialize(new { source = modsDir, files = manifest }));
        return dir;
    }

    /// <summary>Writes one test file into <paramref name="folder"/> through the pipeline, verifies it, and removes it. Null on success.</summary>
    private string? Probe(KnownInstallation installation, GameProfile profile, string folder)
    {
        var root = installation.RootPath;
        long? probeVersion = null;
        var target = Path.Combine(folder, $"ObsidianMM-check-{Guid.NewGuid():N}"[..34] + ".txt");
        try
        {
            var (stored, file) = ImportProbe(target);
            var registration = mods.RegisterPending(installation.Id, ProbeModName, stored, "verification-probe.txt", [file]);
            probeVersion = registration.ModVersionId;
            mods.MarkInstalled(installation.Id, registration.ModVersionId);
            var source = Path.Combine(paths.LibraryRoot, SafeFiles.ToPlatform(stored.RelativePath));
            var plan = coordinator.PlanInstall(new InstallationTarget(installation.Id, root), folder,
                [new DeploymentFile(file.TargetRelativePath, source, file.Sha256, file.SizeBytes, registration.ModFileIdsByTarget[file.TargetRelativePath])]);
            coordinator.Execute(plan);
            if (SafeFiles.Sha256OrNull(Path.Combine(root, SafeFiles.ToPlatform(target))) != file.Sha256)
            {
                throw new IOException("The test file did not verify after writing.");
            }

            RemoveProbe(installation, profile, registration.ModVersionId);
            probeVersion = null;
            if (File.Exists(Path.Combine(root, SafeFiles.ToPlatform(target))))
            {
                throw new IOException("The test file is still there after removal.");
            }

            return null;
        }
        catch (Exception ex) when (ex is DeploymentRefusedException or DeploymentFailedException or IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            if (probeVersion is { } leftover)
            {
                TryRemoveProbe(installation, profile, leftover);
            }

            return ex.Message;
        }
    }

    /// <summary>Size and last write time of every file under a folder (no hashing: the game's own files can be large).</summary>
    private static Dictionary<string, (long, long)> Listing(string folder)
    {
        var result = new Dictionary<string, (long, long)>(StringComparer.OrdinalIgnoreCase);
        if (!Directory.Exists(folder))
        {
            return result;
        }

        foreach (var entry in new DirectoryInfo(folder).EnumerateFileSystemInfos("*", SearchOption.AllDirectories))
        {
            if (SafeFiles.IsLink(entry))
            {
                throw new InvalidOperationException($"The folder contains a link ({entry.Name}). ObsidianMM will not install frameworks there.");
            }

            if (entry is FileInfo file && result.Count < 100_000)
            {
                result[Path.GetRelativePath(folder, file.FullName)] = (file.Length, file.LastWriteTimeUtc.Ticks);
            }
        }

        return result;
    }

    private (StoredArchive Stored, TargetFile File) ImportProbe(string target)
    {
        Directory.CreateDirectory(paths.LibraryTempDirectory);
        var temp = Path.Combine(paths.LibraryTempDirectory, "probe-" + Guid.NewGuid().ToString("N") + ".txt");
        var bytes = Encoding.UTF8.GetBytes(
            "ObsidianMM verification check. This file is written and removed again automatically; the game ignores .txt files.\n"
            + Guid.NewGuid().ToString("N") + "\n");
        File.WriteAllBytes(temp, bytes);
        try
        {
            var stored = library.Import(temp);
            var sha = Convert.ToHexStringLower(SHA256.HashData(bytes));
            return (stored, new TargetFile(Path.GetFileName(target), target, sha, bytes.Length));
        }
        finally
        {
            File.Delete(temp);
        }
    }

    private void RemoveProbe(KnownInstallation installation, GameProfile profile, long versionId)
    {
        var ids = mods.GetFiles(versionId).Select(f => f.ModFileId).ToList();
        var root = DeployRoots.For(profile, mods.GetFiles(versionId).Select(f => f.TargetRelativePath));
        var plan = coordinator.PlanUninstall(new InstallationTarget(installation.Id, installation.RootPath), root, ids);
        if (plan.Steps.Count > 0)
        {
            coordinator.Execute(plan);
        }

        mods.RemoveInstalled(installation.Id, versionId);
    }

    private void TryRemoveProbe(KnownInstallation installation, GameProfile profile, long versionId)
    {
        try
        {
            RemoveProbe(installation, profile, versionId);
        }
        catch (Exception ex) when (ex is DeploymentRefusedException or DeploymentFailedException or IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            // Left registered under ProbeModName: it shows in the installed list and is cleaned on the next check.
        }
    }

    private void CleanLeftoverProbes(KnownInstallation installation, GameProfile profile)
    {
        foreach (var leftover in mods.ListInstalled(installation.Id).Where(m => m.Name == ProbeModName))
        {
            TryRemoveProbe(installation, profile, leftover.ModVersionId);
        }
    }
}
