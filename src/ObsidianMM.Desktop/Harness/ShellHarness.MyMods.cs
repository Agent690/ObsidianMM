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

internal sealed partial class ShellHarness
{
    /// <summary>My Mods with synthetic archives on the fixture game: archive checks, install previews (dry run), the installed list, the verification check, versions and compatibility.</summary>
    private void MyModsScreens(string directory, List<string> written, ArchiveFixtures archives)
    {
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
        // Regression: a blocked plan must keep its Cancel button visibly inside the page when the viewport is short.
        Resize(1266, 680);
        Flush();
        try
        {
            CheckPendingCancelBounds(_window.PageHost);
            File.WriteAllText(Path.Combine(directory, "mymods-plan-cancel-result.txt"), "PASS: Cancel is visible.");
        }
        catch (InvalidOperationException ex)
        {
            File.WriteAllText(Path.Combine(directory, "mymods-plan-cancel-result.txt"), ex.Message);
            throw;
        }
        written.Add(Save(directory, "mymods-8-blocked-narrow.png", 1.0));
        // Same blocked plan in an actually constrained WPF window at the largest app size.
        WithConstrainedMonitor(root =>
        {
            CheckShellFits(root, "constrained monitor blocked plan");
            CheckPendingCancelBounds(_window.PageHost);
            File.WriteAllText(Path.Combine(directory, "mymods-constrained-plan-cancel-result.txt"),
                "PASS: blocked-plan Cancel is visible within the constrained WPF client.");
        });
        Resize(1280, 1500);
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
        // BUG-050: after clicking Check files at the bottom of a scrolled viewport, the new result must be visible
        // without another scroll. Use the real fixture deployment, the actual WPF visual tree and the command.
        Resize(1426, 893);
        CheckIntegrityResultBounds();
        written.Add(Save(directory, "mymods-integrity-result.png", 1.0));
        WithConstrainedMonitor(_ => CheckIntegrityResultBounds());
        File.WriteAllText(Path.Combine(directory, "mymods-integrity-result.txt"), "PASS: Check files result is visible immediately at both viewport sizes.");
        Resize(1280, 1500);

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

        // Details pane for the fixture mod: facts and the files it put in the game folder, read from the real database.
        Shell.MyMods.Installed.InstalledMods[0].ShowDetailsCommand.Execute(null);
        Flush();
        if (!Shell.MyMods.Installed.HasDetails || Shell.MyMods.Installed.DetailsFiles.Count == 0)
        {
            throw new InvalidOperationException("The details pane did not list the fixture mod's files: " + Shell.MyMods.Installed.DetailsFilesSummary);
        }

        written.Add(Save(directory, "mymods-13-details.png", 1.0));
        Shell.MyMods.Installed.CloseDetailsCommand.Execute(null);

        // Filter chips need two mods: a second, disabled fixture mod is registered for this screenshot only (never
        // deployed), shown with the Disabled filter, then its registration is removed again.
        var second = SeedDisabledFixtureMod(archives.Options, "Hood (fixture)", @"b1\Content\Paks\~mods\Hood_P.pak");
        Shell.MyMods.Installed.RefreshInstalled();
        Shell.MyMods.Installed.Filter = InstalledModFilter.Disabled;
        Flush();
        if (!Shell.MyMods.Installed.CanFilter || Shell.MyMods.Installed.ShownMods.Count != 1)
        {
            throw new InvalidOperationException("The Disabled filter did not show exactly the disabled fixture mod.");
        }

        written.Add(Save(directory, "mymods-14-filter-disabled.png", 1.0));
        Shell.MyMods.Installed.Filter = InstalledModFilter.All;

        // Sort chips with the same two mods: by name, with the note that the load order doesn't change.
        Shell.MyMods.Installed.Sort = InstalledModSort.Name;
        Flush();
        if (Shell.MyMods.Installed.ShownMods[0].Mod.Name != "Cloak (fixture)" || !Shell.MyMods.Installed.HasSortNote)
        {
            throw new InvalidOperationException("Sorting by name did not put Cloak (fixture) first with the load-order note.");
        }

        written.Add(Save(directory, "mymods-15-sort-name.png", 1.0));

        // U04: two mods selected (the bulk bar shows), the first one focused, then Delete's plan pinned at the bottom.
        var installed = Shell.MyMods.Installed;
        installed.ShownMods[0].IsSelected = true;
        if (installed.ShownMods.Count > 1)
        {
            installed.ShownMods[1].IsSelected = true;
        }

        installed.FocusedRow = installed.ShownMods[0];
        Flush();
        written.Add(Save(directory, "mymods-16-selection.png", 1.0));
        installed.ClearSelectionCommand.Execute(null);
        Await(() => installed.UninstallRowCommand.ExecuteAsync(installed.ShownMods[0]));
        Flush();
        if (!installed.HasPending)
        {
            throw new InvalidOperationException("Delete on a row did not prepare its uninstall plan.");
        }

        if (installed.PendingConfirmation is not { CanConfirm: true, Refusal: null } confirmation || !confirmation.Backup.StartsWith("Backs up", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("The uninstall plan did not show a ready Safety Confirmation with its backup.");
        }

        written.Add(Save(directory, "mymods-17-plan-bar.png", 1.0));
        installed.CancelPendingCommand.Execute(null);
        Flush();

        // The compatibility check with files, and one mod's checks in its details pane.
        Await(() => installed.CheckCompatibilityCommand.ExecuteAsync(null));
        Flush();
        if (!installed.HasCompatibilitySummary || installed.SystemChecks.Count == 0 || !installed.ShownMods[0].HasCompatibilityLevel)
        {
            throw new InvalidOperationException("Check compatibility did not show a summary, this PC and a level on each row.");
        }

        written.Add(Save(directory, "mymods-18-compatibility.png", 1.0));
        installed.OpenDetailsCommand.Execute(installed.ShownMods[0]);
        Flush();
        if (installed.DetailsCompatibility.Count == 0)
        {
            throw new InvalidOperationException("The details pane did not list the mod's compatibility checks.");
        }

        written.Add(Save(directory, "mymods-19-compatibility-details.png", 1.0));
        installed.CloseDetailsCommand.Execute(null);
        Flush();
        Shell.MyMods.Installed.Sort = InstalledModSort.LoadOrder;
        var game = _services.GetRequiredService<IActiveGame>().ActiveInstallation!;
        _services.GetRequiredService<IModRepository>().RemoveInstalled(game.Id, second);
        Shell.MyMods.Installed.RefreshInstalled();
    }

    private void CheckIntegrityResultBounds()
    {
        var installed = Shell.MyMods.Installed;
        installed.ClearPerGameState();
        Flush();
        var host = _window.PageHost;
        var scroll = FindNamedElement(host, "MyModsScroll") as System.Windows.Controls.ScrollViewer
            ?? throw new InvalidOperationException("My Mods scroll viewer missing.");

        T? Find<T>(DependencyObject node, Func<T, bool> predicate) where T : FrameworkElement
        {
            if (node is T match && predicate(match))
            {
                return match;
            }
            for (var index = 0; index < VisualTreeHelper.GetChildrenCount(node); index++)
            {
                if (Find<T>(VisualTreeHelper.GetChild(node, index), predicate) is { } child)
                {
                    return child;
                }
            }
            return null;
        }

        var button = Find<System.Windows.Controls.Button>(host, b => b.Command == installed.CheckFilesCommand)
            ?? throw new InvalidOperationException("Check files button missing.");
        button.BringIntoView();
        Flush();
        var buttonBounds = button.TransformToAncestor(scroll).TransformBounds(new Rect(button.RenderSize));
        scroll.ScrollToVerticalOffset(scroll.VerticalOffset + buttonBounds.Bottom - scroll.ViewportHeight + 2);
        Flush();
        installed.CheckFilesCommand.Execute(null);
        Flush();
        if (!installed.LifecycleStatus.Contains("all are exactly as installed", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Fixture integrity check did not pass: " + installed.LifecycleStatus);
        }
        var status = Find<System.Windows.Controls.TextBlock>(host, t => t.Text == installed.LifecycleStatus)
            ?? throw new InvalidOperationException("Check files status text missing.");
        if (!status.IsVisible || status.ActualHeight <= 0)
        {
            throw new InvalidOperationException("BUG-050: Check files status is not visible.");
        }
        for (DependencyObject? parent = VisualTreeHelper.GetParent(status); parent is FrameworkElement element; parent = VisualTreeHelper.GetParent(parent))
        {
            var bounds = status.TransformToAncestor(element).TransformBounds(new Rect(status.RenderSize));
            if ((element is System.Windows.Controls.ScrollContentPresenter || ReferenceEquals(element, host))
                && !new Rect(element.RenderSize).Contains(bounds))
            {
                throw new InvalidOperationException($"BUG-050: Check files status is clipped in {element.GetType().Name}: {bounds}; viewport {element.RenderSize}.");
            }
            if (ReferenceEquals(element, host))
            {
                break;
            }
        }
    }
    private void CheckPendingCancelBounds(FrameworkElement host)
    {
        System.Windows.Controls.Button? FindCancel(DependencyObject node)
        {
            if (node is System.Windows.Controls.Button button && button.Command == Shell.MyMods.Installed.CancelPendingCommand)
            {
                return button;
            }
            for (var i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
            {
                if (FindCancel(VisualTreeHelper.GetChild(node, i)) is { } match)
                {
                    return match;
                }
            }
            return null;
        }

        var cancel = FindCancel(host) ?? throw new InvalidOperationException("Fixture plan Cancel is missing.");
        if (!cancel.IsVisible || cancel.ActualHeight <= 0)
        {
            throw new InvalidOperationException("Fixture plan Cancel is not visible.");
        }
        for (DependencyObject? parent = VisualTreeHelper.GetParent(cancel); parent is FrameworkElement element; parent = VisualTreeHelper.GetParent(parent))
        {
            var bounds = cancel.TransformToAncestor(element).TransformBounds(new Rect(cancel.RenderSize));
            var clip = System.Windows.Controls.Primitives.LayoutInformation.GetLayoutClip(element);
            if (clip is not null && !clip.Bounds.Contains(bounds)
                || ReferenceEquals(element, host) && !new Rect(element.RenderSize).Contains(bounds))
            {
                throw new InvalidOperationException($"Fixture plan Cancel is clipped in {element.GetType().Name}: {bounds}.");
            }
            if (ReferenceEquals(element, host))
            {
                break;
            }
        }
    }
    private long SeedDisabledFixtureMod(string archivePath, string name = "Cloak (fixture)", string target = @"b1\Content\Paks\~mods\Cloak_P.pak")
    {
        var installation = _services.GetRequiredService<IActiveGame>().ActiveInstallation
            ?? throw new InvalidOperationException("The fixture game is not active.");
        var stored = _services.GetRequiredService<IContentLibrary>().Import(archivePath);
        var content = System.Text.Encoding.UTF8.GetBytes("light");
        var file = new TargetFile(@"Option B - Light\Cloak_P.pak", target,
            Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(content)), content.Length);
        var mods = _services.GetRequiredService<IModRepository>();
        var registration = mods.RegisterPending(installation.Id, name, stored, Path.GetFileName(archivePath), [file]);
        mods.MarkInstalled(installation.Id, registration.ModVersionId);
        mods.SetEnabled(installation.Id, registration.ModVersionId, false);
        return registration.ModVersionId;
    }
}
