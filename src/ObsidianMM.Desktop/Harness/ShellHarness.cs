using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Extensions.DependencyInjection;
using ObsidianMM.Core.Classification;
using ObsidianMM.Core.Downloads;
using ObsidianMM.Core.Installation;
using ObsidianMM.Core.Storage;
using ObsidianMM.Core.Updates;
using ObsidianMM.Desktop.Navigation;
using ObsidianMM.Desktop.ViewModels;
using ObsidianMM.Games;

namespace ObsidianMM.Desktop.Harness;

/// <summary>
/// Non-interactive checks used by CI. Shows the shell off-screen, exercises it and optionally writes PNG evidence.
/// Never saves settings and never touches game or mod files.
/// </summary>
internal sealed class ShellHarness : IDisposable
{
    private readonly MainWindow _window;
    private readonly IServiceProvider _services;
    private double _layoutWidth;
    private double _layoutHeight;

    public ShellHarness(IServiceProvider services, double width = 1280, double height = 720)
    {
        _services = services;
        _window = services.GetRequiredService<MainWindow>();
        Shell = services.GetRequiredService<ShellViewModel>();

        _window.WindowStartupLocation = WindowStartupLocation.Manual;
        _window.Left = -20000;
        _window.Top = -20000;
        _window.Width = width;
        _window.Height = height;
        _layoutWidth = width;
        _layoutHeight = height;
        _window.ShowActivated = false;
        _window.ShowInTaskbar = false;
        _window.Show();
        Flush();
    }

    public ShellViewModel Shell { get; }

    public MainWindow Window => _window;

    /// <summary>Lets bindings, resource lookups and layout settle before checks or rendering.</summary>
    public void Flush()
    {
        _window.UpdateLayout();
        _window.Dispatcher.Invoke(static () => { }, DispatcherPriority.Background);
        _window.UpdateLayout();
    }

    /// <summary>
    /// Resizes the real window (used by the self-check) and records the intended layout size for screenshots.
    /// CI screens can be smaller than the window; Windows then clamps the window, so screenshots lay the
    /// content out at the intended size directly (see <see cref="Save"/>).
    /// </summary>
    public void Resize(double width, double height)
    {
        _layoutWidth = width;
        _layoutHeight = height;
        _window.Width = width;
        _window.Height = height;
        Flush();
    }

    /// <summary>Runs an async view-model action on the UI thread and waits for it without blocking the dispatcher.</summary>
    public void Await(Func<Task> action)
    {
        var task = action();
        var frame = new DispatcherFrame();
        task.ContinueWith(_ => frame.Continue = false, TaskScheduler.Default);
        Dispatcher.PushFrame(frame);
        task.GetAwaiter().GetResult();
        Flush();
    }

    /// <summary>Self-check: render every page, every theme, effects off and on, the palette and the narrow layout.</summary>
    public void RunSelfCheck()
    {
        foreach (var page in Shell.Pages)
        {
            Shell.NavigateTo(page.Key);
            Flush();
        }

        Shell.NavigateTo(PageKey.Settings);
        foreach (var theme in Shell.Appearance.Themes)
        {
            Shell.Appearance.SelectedTheme = theme;
            Flush();
        }

        Shell.Appearance.ReducedEffects = !Shell.Appearance.ReducedEffects;
        Flush();
        Shell.Appearance.Cancel();
        Flush();
        if (Shell.Appearance.IsDirty)
        {
            throw new InvalidOperationException("Cancel did not restore the saved appearance.");
        }

        // Games: a scan with no detectors must finish and report honestly, and a bad manual folder must be refused.
        Shell.NavigateTo(PageKey.Games);
        Await(Shell.Games.ScanAsync);
        if (Shell.Games.HasFound || Shell.Games.HasInstalled)
        {
            throw new InvalidOperationException("Self-check scan found games although no detectors were configured.");
        }

        Shell.Games.AddManual(Path.GetTempPath());
        if (Shell.Games.HasInstalled)
        {
            throw new InvalidOperationException("A folder without game files was accepted.");
        }

        Flush();

        // My Mods: a fixture archive is checked end to end, and a traversal archive is refused.
        var scratch = Path.Combine(Path.GetTempPath(), "ObsidianMM-selfcheck-archives-" + Guid.NewGuid().ToString("N"));
        try
        {
            var archives = CheckFixtures.CreateArchives(scratch);
            Shell.NavigateTo(PageKey.MyMods);
            Await(() => Shell.MyMods.Check.CheckAsync(archives.ScriptMod));
            if (Shell.MyMods.Check.HasError || Shell.MyMods.Check.Files.Count != 3 || Shell.MyMods.Check.Excluded.Count != 1
                || Shell.MyMods.Check.ClassificationStatus != Core.Classification.ClassificationStatus.Unsupported)
            {
                throw new InvalidOperationException($"Archive check gave an unexpected result: {Shell.MyMods.Check.ErrorText}");
            }

            // No game is chosen in the self-check: the report names the games the archive fits and shows no target paths.
            Await(() => Shell.MyMods.Check.CheckAsync(archives.PakMod));
            if (Shell.MyMods.Check.ClassificationStatus != Core.Classification.ClassificationStatus.Ready || Shell.MyMods.Check.Targets.Count != 0
                || !Shell.MyMods.Check.StatusText.StartsWith("Fits Black Myth: Wukong, Stellar Blade.", StringComparison.Ordinal))
            {
                throw new InvalidOperationException("A complete IoStore fixture was not reported as fitting every supported game: " + Shell.MyMods.Check.StatusText);
            }

            Await(() => Shell.MyMods.Check.CheckAsync(archives.Options));
            if (Shell.MyMods.Check.ClassificationStatus != Core.Classification.ClassificationStatus.NeedsChoice || Shell.MyMods.Check.Options.Count != 2)
            {
                throw new InvalidOperationException("An archive with alternatives was not offered as a choice.");
            }

            Await(() => Shell.MyMods.Check.CheckAsync(archives.Traversal));
            if (!Shell.MyMods.Check.HasError)
            {
                throw new InvalidOperationException("A path-traversal archive was not refused.");
            }

            if (!Shell.MyMods.Install.InstallAvailable || Shell.MyMods.Install.CanPreviewInstall)
            {
                throw new InvalidOperationException("Install preview must be wired but unavailable without a checked archive and an active game.");
            }
        }
        finally
        {
            CheckFixtures.TryDelete(scratch);
        }

        Shell.Palette.Open();
        Shell.Palette.Query = "theme";
        Flush();
        Shell.Palette.Close();

        Resize(1000, 700);
        if (Shell.IsRightRailVisible)
        {
            throw new InvalidOperationException("Right rail did not collapse in a narrow window.");
        }
    }

    /// <summary>Writes PNG evidence: every theme on Settings, DPI scales, reduced effects, palette and narrow layout.</summary>
    public IReadOnlyList<string> RenderScreenshots(string directory)
    {
        Directory.CreateDirectory(directory);
        var written = new List<string>();

        Shell.NavigateTo(PageKey.Settings);
        foreach (var theme in Shell.Appearance.Themes)
        {
            Shell.Appearance.SelectedTheme = theme;
            Flush();
            written.Add(Save(directory, $"theme-{theme.Id}-settings-1280x720-100.png", 1.0));
        }

        Shell.Appearance.Cancel();
        Shell.NavigateTo(PageKey.MyMods);
        Flush();
        written.Add(Save(directory, "cyan-mymods-1280x720-100.png", 1.0));
        written.Add(Save(directory, "cyan-mymods-1280x720-150.png", 1.5));
        written.Add(Save(directory, "cyan-mymods-1280x720-200.png", 2.0));

        Resize(1920, 1080);
        written.Add(Save(directory, "cyan-mymods-1920x1080-100.png", 1.0));

        Shell.Appearance.ReducedEffects = true;
        Shell.NavigateTo(PageKey.Settings);
        Resize(1280, 720);
        written.Add(Save(directory, "cyan-settings-reduced-effects.png", 1.0));
        Shell.Appearance.Cancel();

        Shell.NavigateTo(PageKey.Overview);
        Shell.Palette.Open();
        Shell.Palette.Query = "go";
        Flush();
        written.Add(Save(directory, "cyan-command-palette.png", 1.0));
        Shell.Palette.Close();

        // Games page with a synthetic fixture install (clearly labelled "fixture" build): before scan, found, added.
        Shell.NavigateTo(PageKey.Games);
        written.Add(Save(directory, "games-1-before-scan.png", 1.0));
        Await(Shell.Games.ScanAsync);
        written.Add(Save(directory, "games-2-fixture-found.png", 1.0));
        // The fixture library holds Wukong and Stellar Blade; the screenshots below use Wukong first.
        Shell.Games.Found.FirstOrDefault(f => f.Candidate.AdapterId == GameProfiles.BlackMythWukong.AdapterId)?.AddCommand.Execute(null);

        written.Add(Save(directory, "games-3-fixture-added.png", 1.0));

        // My Mods archive check with synthetic fixtures: accepted report, then a refused traversal archive.
        var fixtures = Path.Combine(Path.GetTempPath(), "ObsidianMM-shots-archives-" + Guid.NewGuid().ToString("N"));
        try
        {
            var archives = CheckFixtures.CreateArchives(fixtures);
            Shell.NavigateTo(PageKey.MyMods);
            written.Add(Save(directory, "mymods-1-empty.png", 1.0));
            Await(() => Shell.MyMods.Check.CheckAsync(archives.ScriptMod));
            written.Add(Save(directory, "mymods-2-script-mod-unsupported.png", 1.0));
            Await(() => Shell.MyMods.Check.CheckAsync(archives.Traversal));
            written.Add(Save(directory, "mymods-3-archive-refused.png", 1.0));
            Await(() => Shell.MyMods.Check.CheckAsync(archives.PakMod));
            written.Add(Save(directory, "mymods-4-iostore-ready-with-conflict.png", 1.0));
            Await(() => Shell.MyMods.Check.CheckAsync(archives.Options));
            written.Add(Save(directory, "mymods-5-options.png", 1.0));

            // Install preview against the fixture game. Its Wukong profile is unverified, so this must be a dry run.
            Await(() => Shell.MyMods.Check.CheckAsync(archives.PakMod));
            Await(Shell.MyMods.Install.PreviewInstallAsync);
            if (!Shell.MyMods.Install.HasPreview || !Shell.MyMods.Install.IsDryRunOnly || Shell.MyMods.Install.InstallCommand.CanExecute(null))
            {
                throw new InvalidOperationException("Install preview for an unverified game was not a dry run: " + Shell.MyMods.Install.DecisionText + " " + Shell.MyMods.Install.InstallResultText);
            }

            // Tall layout so the whole report, including the install panel below the fold, is visible in one image.
            Resize(1280, 1500);
            written.Add(Save(directory, "mymods-6-install-preview-dry-run.png", 1.0));
            Shell.MyMods.Install.DiscardPreview();

            // Options archive with one option chosen: no collision, so the dry run shows the exact plan.
            Await(() => Shell.MyMods.Check.CheckAsync(archives.Options));
            Await(Shell.MyMods.Install.PreviewInstallAsync);
            Shell.MyMods.Install.VariantChoices[^1].IsSelected = true;
            if (!Shell.MyMods.Install.IsDryRunOnly || Shell.MyMods.Install.PlanLines.Count != 1 || Shell.MyMods.Install.CanInstall)
            {
                throw new InvalidOperationException("Dry-run preview of a chosen option did not show exactly one planned file.");
            }

            written.Add(Save(directory, "mymods-7-install-dry-run-plan.png", 1.0));
            Shell.MyMods.Install.DiscardPreview();

            // Installed-mods list. Screenshot fixture only: a disabled mod is registered straight into this throwaway
            // database (the unverified fixture game cannot receive a real install). Enabling it must stay blocked.
            SeedDisabledFixtureMod(archives.Options);
            Shell.MyMods.Installed.RefreshInstalled();
            Await(() => Shell.MyMods.Installed.InstalledMods[0].ToggleCommand.ExecuteAsync(null));
            if (Shell.MyMods.Installed.CanApplyPending || !Shell.MyMods.Installed.HasPendingBlockers)
            {
                throw new InvalidOperationException("Enabling a mod on an unverified game was not blocked.");
            }

            written.Add(Save(directory, "mymods-8-installed-enable-blocked.png", 1.0));
            Shell.MyMods.Installed.CancelPendingCommand.Execute(null);

            // Verification check on the throwaway fixture game (never a real game here): preview, approve, run.
            Shell.MyMods.Verification.PreviewVerificationCommand.Execute(null);
            written.Add(Save(directory, "mymods-9-verification-preview.png", 1.0));
            Shell.MyMods.Verification.VerificationApproved = true;
            Await(() => Shell.MyMods.Verification.RunVerificationCommand.ExecuteAsync(null));
            if (!Shell.MyMods.Verification.IsVerifiedByCheck)
            {
                throw new InvalidOperationException("The verification check failed on the fixture game: " + string.Join(" | ", Shell.MyMods.Verification.VerificationSteps));
            }

            written.Add(Save(directory, "mymods-10-verification-passed.png", 1.0));

            // With the fixture game verified, enabling the fixture mod is a real, applied plan.
            Await(() => Shell.MyMods.Installed.InstalledMods[0].ToggleCommand.ExecuteAsync(null));
            if (!Shell.MyMods.Installed.CanApplyPending)
            {
                throw new InvalidOperationException("Enabling on the verified fixture game was still blocked.");
            }

            Await(() => Shell.MyMods.Installed.ApplyPendingCommand.ExecuteAsync(null));
            if (!Shell.MyMods.Installed.InstalledMods[0].IsEnabled)
            {
                throw new InvalidOperationException("Enabling the fixture mod did not apply: " + string.Join(" | ", Shell.MyMods.Installed.ResultLines));
            }

            written.Add(Save(directory, "mymods-11-enabled-after-verification.png", 1.0));

            // Versions and compatibility: the fixture mod linked to a fixture Nexus file, then confirmed on this build.
            var fixtureVersion = Shell.MyMods.Installed.InstalledMods[0].Mod.ModVersionId;
            _services.GetRequiredService<IProviderLinkStore>().Link(fixtureVersion, new ProviderFileRef(ProviderFileRef.Nexus, "blackmythwukong", 1, 1), "1.0");
            Shell.MyMods.Installed.RefreshInstalled();
            Shell.MyMods.Installed.InstalledMods[0].WorksCommand.Execute(null);
            if (!Shell.MyMods.Installed.InstalledMods[0].HasPage || Shell.MyMods.Installed.InstalledMods[0].CompatibilityText?.Contains("confirmed it works", StringComparison.Ordinal) != true)
            {
                throw new InvalidOperationException("The version and compatibility details did not show: " + Shell.MyMods.Installed.InstalledMods[0].CompatibilityText);
            }

            written.Add(Save(directory, "mymods-12-version-and-compatibility.png", 1.0));

            // Frameworks (Phase 15) on the verified fixture game: the check covered the framework folder, a framework
            // install needs a separate consent, and the installed framework shows on the Frameworks page.
            Shell.NavigateTo(PageKey.Frameworks);
            if (Shell.Frameworks is not { FrameworksAllowed: true } frameworks)
            {
                throw new InvalidOperationException("The framework folder check did not allow frameworks on the fixture game: " + Shell.Frameworks?.FolderCheckText);
            }

            written.Add(Save(directory, "frameworks-1-folder-checked.png", 1.0));
            Shell.NavigateTo(PageKey.MyMods);
            Await(() => Shell.MyMods.Check.CheckAsync(archives.Ue4ss));
            Await(Shell.MyMods.Install.PreviewInstallAsync);
            if (!Shell.MyMods.Install.CodeConsentRequired || Shell.MyMods.Install.InstallCommand.CanExecute(null))
            {
                throw new InvalidOperationException("A framework install did not require consent: " + Shell.MyMods.Install.DecisionText + " " + string.Join(" | ", Shell.MyMods.Install.Blockers));
            }

            Resize(1280, 2700); // Tall enough to show the consent box and the disabled Install button under the report.
            written.Add(Save(directory, "frameworks-2-consent-required.png", 1.0));
            Shell.MyMods.Install.CodeConsent = true;
            Await(() => Shell.MyMods.Install.InstallCommand.ExecuteAsync(null));
            Shell.NavigateTo(PageKey.Frameworks);
            if (!frameworks.Frameworks[0].IsInstalled)
            {
                throw new InvalidOperationException("The fixture framework did not install: " + Shell.MyMods.Install.InstallResultText + " " + Shell.MyMods.Install.DecisionText);
            }

            Resize(1280, 900);
            written.Add(Save(directory, "frameworks-3-ue4ss-installed.png", 1.0));
            Shell.NavigateTo(PageKey.MyMods);

            // Profiles (Phase 16) on the fixture game: a copy, a test profile, Last Known Good and one relationship.
            if (Shell.Profiles is { } profiles)
            {
                Shell.NavigateTo(PageKey.Profiles);
                profiles.NewName = "Light";
                profiles.CreateCommand.Execute(null);
                profiles.NewName = "Try new mods";
                profiles.CreateTestCommand.Execute(null);
                profiles.MarkGoodCommand.Execute(null);
                profiles.RelationFrom = profiles.ModChoices.First(c => c.Name.StartsWith("Cloak", StringComparison.Ordinal));
                profiles.RelationTo = profiles.ModChoices.First(c => c.Name.StartsWith("UE4SS", StringComparison.Ordinal));
                profiles.AddRelationCommand.Execute(null);
                if (profiles.Profiles.Count != 3 || profiles.Relations.Count != 1)
                {
                    throw new InvalidOperationException("Profiles were not created: " + profiles.StatusText);
                }

                Resize(1280, 1300);
                written.Add(Save(directory, "profiles-1-page.png", 1.0));

                // Switch to the test profile (a preview on My Mods), then disable a mod there.
                Await(() => profiles.Profiles[2].SwitchCommand.ExecuteAsync(null));
                if (!Shell.MyMods.Installed.CanApplyPending)
                {
                    throw new InvalidOperationException("Switching to the test profile was blocked: " + string.Join(" | ", Shell.MyMods.Installed.PendingBlockers));
                }

                Await(() => Shell.MyMods.Installed.ApplyPendingCommand.ExecuteAsync(null));
                Await(() => Shell.MyMods.Installed.InstalledMods.First(r => r.Name.StartsWith("Cloak", StringComparison.Ordinal)).ToggleCommand.ExecuteAsync(null));
                Await(() => Shell.MyMods.Installed.ApplyPendingCommand.ExecuteAsync(null));
                Shell.NavigateTo(PageKey.Profiles);
                if (!profiles.InTestProfile)
                {
                    throw new InvalidOperationException("The test profile did not become active.");
                }

                written.Add(Save(directory, "profiles-2-in-test-profile.png", 1.0));

                // Go back: the preview re-enables the mod that was disabled in the test profile.
                Await(() => profiles.ReturnCommand.ExecuteAsync(null));
                written.Add(Save(directory, "profiles-3-switch-back-preview.png", 1.0));
                Await(() => Shell.MyMods.Installed.ApplyPendingCommand.ExecuteAsync(null));
                if (!Shell.MyMods.Installed.InstalledMods.First(r => r.Name.StartsWith("Cloak", StringComparison.Ordinal)).IsEnabled)
                {
                    throw new InvalidOperationException("Going back to the previous profile did not re-enable the mod.");
                }
            }

            // Backups and Diagnostics (Phase 17): a fixture save is backed up, changed, and restored from a preview.
            var game = _services.GetRequiredService<IActiveGame>().ActiveInstallation!;
            var save = Path.Combine(game.RootPath, "b1", "Saved", "SaveGames", "76561198000000000", "ArchiveSaveFile.1.sav");
            Directory.CreateDirectory(Path.GetDirectoryName(save)!);
            File.WriteAllText(save, "fixture save: chapter three");
            Shell.NavigateTo(PageKey.Backups);
            if (Shell.CurrentPage.Body is not BackupsViewModel backups)
            {
                throw new InvalidOperationException("The Backups page is missing.");
            }

            backups.Refresh();
            backups.Label = "Before the chapter four boss";
            Await(() => backups.BackUpCommand.ExecuteAsync(null));
            if (!backups.HasSnapshots)
            {
                throw new InvalidOperationException("The fixture save was not backed up: " + backups.StatusText);
            }

            Resize(1280, 900);
            written.Add(Save(directory, "backups-1-snapshot.png", 1.0));
            File.WriteAllText(save, "fixture save: damaged");
            Await(() => backups.Snapshots[0].RestoreCommand.ExecuteAsync(null));
            written.Add(Save(directory, "backups-2-restore-preview.png", 1.0));
            Await(() => backups.ConfirmRestoreCommand.ExecuteAsync(null));
            if (File.ReadAllText(save) != "fixture save: chapter three")
            {
                throw new InvalidOperationException("The restore did not bring the save back: " + backups.StatusText);
            }

            Shell.NavigateTo(PageKey.Diagnostics);
            if (Shell.Diagnostics is { } diagnostics)
            {
                Await(diagnostics.RunChecksAsync);
                Await(() => diagnostics.MeasureStorageCommand.ExecuteAsync(null));
                if (diagnostics.Findings.Any(f => f.IsBlocker))
                {
                    throw new InvalidOperationException("Mod Doctor found a blocker on the fixture game: " + string.Join(" | ", diagnostics.Findings.Where(f => f.IsBlocker).Select(f => f.Title)));
                }

                Resize(1280, 1500);
                written.Add(Save(directory, "diagnostics-1-doctor-and-storage.png", 1.0));
            }

            Resize(1280, 720);

            // Downloads page: a watched fixture folder with one finished archive, found by two bounded scans.
            if (Shell.Downloads is { } downloads)
            {
                var folder = Path.Combine(Path.GetDirectoryName(archives.PakMod)!, "browser-downloads");
                Directory.CreateDirectory(folder);
                var copy = Path.Combine(folder, "ExampleMod-1-0.zip");
                File.Copy(archives.PakMod, copy, overwrite: true);
                File.SetLastWriteTimeUtc(copy, DateTime.UtcNow.AddMinutes(-5));
                File.WriteAllText(Path.Combine(folder, "Other.zip.crdownload"), "still downloading");
                _services.GetRequiredService<IWatchedFolderStore>().AddFolder(folder);
                var scanner = _services.GetRequiredService<IDownloadFolderScanner>();
                scanner.Restart();
                Await(() => scanner.ReconcileAsync());
                Await(() => scanner.ReconcileAsync());
                downloads.Refresh();
                if (downloads.Found.Count != 1 || !downloads.Found[0].CanCheck)
                {
                    throw new InvalidOperationException("The finished fixture archive was not found exactly once (the partial one must be ignored).");
                }

                Shell.NavigateTo(PageKey.Downloads);
                Resize(1280, 720);
                written.Add(Save(directory, "downloads-1-watched-folder.png", 1.0));
            }
        }
        finally
        {
            CheckFixtures.TryDelete(fixtures);
        }

        // Nexus Mods page: not connected, so a clicked link is not downloaded and the browser is offered instead.
        if (Shell.Nexus is { } nexus)
        {
            Shell.NavigateTo(PageKey.NexusMods);
            Resize(1280, 720);
            written.Add(Save(directory, "nexus-1-not-connected.png", 1.0));
            Await(() => nexus.HandleLinkAsync("nxm://blackmythwukong/mods/19/files/100?key=fixture&expires=4102444800"));
            if (nexus.IsConnected || !nexus.HasFallback)
            {
                throw new InvalidOperationException("A link without a connected account must not start a download.");
            }

            written.Add(Save(directory, "nexus-2-link-without-account.png", 1.0));
        }

        written.AddRange(StellarBladeScreens(directory));

        Shell.NavigateTo(PageKey.Overview);
        Resize(1000, 700);
        written.Add(Save(directory, "cyan-overview-1000x700-narrow.png", 1.0));

        return written;
    }

    private void SeedDisabledFixtureMod(string archivePath)
    {
        var installation = _services.GetRequiredService<IActiveGame>().ActiveInstallation
            ?? throw new InvalidOperationException("The fixture game is not active.");
        var stored = _services.GetRequiredService<IContentLibrary>().Import(archivePath);
        var content = System.Text.Encoding.UTF8.GetBytes("light");
        var file = new TargetFile(@"Option B - Light\Cloak_P.pak", @"b1\Content\Paks\~mods\Cloak_P.pak",
            Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(content)), content.Length);
        var mods = _services.GetRequiredService<IModRepository>();
        var registration = mods.RegisterPending(installation.Id, "Cloak (fixture)", stored, Path.GetFileName(archivePath), [file]);
        mods.MarkInstalled(installation.Id, registration.ModVersionId);
        mods.SetEnabled(installation.Id, registration.ModVersionId, false);
    }

    public void Dispose() => _window.Close();

    /// <summary>
    /// Phase 18: the second game. Stellar Blade is added from the fixture library, chosen as the game in use, and a fixture PAK
    /// is checked against it: the plan must target SB\Content\Paks\~mods and stay a dry run (unverified build). Wukong is
    /// chosen again afterwards.
    /// </summary>
    private List<string> StellarBladeScreens(string directory)
    {
        var written = new List<string>();
        Shell.NavigateTo(PageKey.Games);
        Resize(1280, 900);
        if (Shell.Games.Found.FirstOrDefault(f => f.Candidate.AdapterId == GameProfiles.StellarBlade.AdapterId) is not { } found)
        {
            throw new InvalidOperationException("The fixture Stellar Blade install was not found by the scan.");
        }

        found.AddCommand.Execute(null);
        var sb = Shell.Games.Installed.Single(i => i.Installation.AdapterId == GameProfiles.StellarBlade.AdapterId);
        if (Shell.Games.ActiveGameName != GameProfiles.BlackMythWukong.DisplayName || !sb.CanUse)
        {
            throw new InvalidOperationException("Adding a second game must not switch to it, and it must be choosable.");
        }

        sb.UseCommand.Execute(null);
        Flush();
        if (Shell.GameContextText != GameProfiles.StellarBlade.DisplayName)
        {
            throw new InvalidOperationException("Choosing Stellar Blade did not change the game in use: " + Shell.GameContextText);
        }

        written.Add(Save(directory, "stellar-blade-1-two-games.png", 1.0));

        var scratch = Path.Combine(Path.GetTempPath(), "ObsidianMM-shots-sb-" + Guid.NewGuid().ToString("N"));
        try
        {
            var archives = CheckFixtures.CreateArchives(scratch);
            Shell.NavigateTo(PageKey.MyMods);
            Await(() => Shell.MyMods.Check.CheckAsync(archives.StellarBladePak));
            Await(Shell.MyMods.Install.PreviewInstallAsync);
            if (!Shell.MyMods.Install.HasPreview || !Shell.MyMods.Install.IsDryRunOnly || Shell.MyMods.Install.InstallCommand.CanExecute(null)
                || !Shell.MyMods.Install.PlanLines.Any(l => l.Contains(@"SB\Content\Paks\~mods\SuitMod_P.pak", StringComparison.OrdinalIgnoreCase)))
            {
                throw new InvalidOperationException("The Stellar Blade preview was not a dry run into SB\\Content\\Paks\\~mods: "
                    + string.Join(" | ", Shell.MyMods.Install.PlanLines) + " " + Shell.MyMods.Install.DecisionText);
            }

            Resize(1280, 1500);
            written.Add(Save(directory, "stellar-blade-2-install-preview-dry-run.png", 1.0));
            Shell.MyMods.Install.DiscardPreview();
        }
        finally
        {
            CheckFixtures.TryDelete(scratch);
        }

        Shell.NavigateTo(PageKey.Games);
        Shell.Games.Installed.Single(i => i.Installation.AdapterId == GameProfiles.BlackMythWukong.AdapterId).UseCommand.Execute(null);
        Resize(1280, 720);
        return written;
    }

    private string Save(string directory, string name, double scale)
    {
        Flush();

        // Apply the width-dependent shell state for the intended size, then lay the root out at exactly
        // that size. No UpdateLayout after this point, or the window's (clamped) size would win again.
        Shell.UpdateWindowWidth(_layoutWidth);
        _window.Dispatcher.Invoke(static () => { }, DispatcherPriority.Background);
        var root = (FrameworkElement)_window.Content;
        var size = new Size(_layoutWidth, _layoutHeight);
        root.Measure(size);
        root.Arrange(new Rect(size));

        var width = (int)Math.Round(_layoutWidth * scale);
        var height = (int)Math.Round(_layoutHeight * scale);

        var bitmap = new RenderTargetBitmap(width, height, 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        bitmap.Render(root);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        var path = Path.Combine(directory, name);
        using (var stream = File.Create(path))
        {
            encoder.Save(stream);
        }

        // Return to the real window layout for whatever runs next.
        Shell.UpdateWindowWidth(_window.ActualWidth);
        Flush();

        return string.Create(CultureInfo.InvariantCulture, $"{name} {width}x{height}");
    }
}
