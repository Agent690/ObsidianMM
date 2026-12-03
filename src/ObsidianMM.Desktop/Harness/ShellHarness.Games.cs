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
    /// <summary>Games page with the fixture library: before the scan, found, Wukong added.</summary>
    private void GamesScreens(string directory, List<string> written)
    {
        // Games page with a synthetic fixture install (clearly labelled "fixture" build): before scan, found, added.
        Shell.NavigateTo(PageKey.Games);
        written.Add(Save(directory, "games-1-before-scan.png", 1.0));
        Await(Shell.Games.ScanAsync);
        written.Add(Save(directory, "games-2-fixture-found.png", 1.0));
        // The fixture library holds Wukong and Stellar Blade; the screenshots below use Wukong first.
        Shell.Games.Found.FirstOrDefault(f => f.Candidate.AdapterId == GameProfiles.BlackMythWukong.AdapterId)?.AddCommand.Execute(null);

        written.Add(Save(directory, "games-3-fixture-added.png", 1.0));
        Resize(1000, 700);
        written.Add(Save(directory, "games-4-fixture-added-narrow.png", 1.0));
        Resize(1280, 720);
    }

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

        // Quick game switch: the game chip in the top bar lists both games; Stellar Blade is chosen there.
        Shell.OpenGameSwitcherCommand.Execute(null);
        Flush();
        written.Add(Save(directory, "game-switcher-open.png", 1.0));
        Shell.SwitchGameCommand.Execute(sb);
        Flush();
        if (Shell.IsGameSwitcherOpen)
        {
            throw new InvalidOperationException("Choosing a game in the switcher did not close it.");
        }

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

        // A theme for Stellar Blade only: Imperial Gold while it is in use, the shared theme again for Wukong.
        Shell.NavigateTo(PageKey.Settings);
        Resize(1280, 1000);
        Shell.Appearance.SelectedTheme = Shell.Appearance.Themes.Single(t => t.Id == "imperial");
        Shell.Appearance.UseThemeForGameOnly = true;
        Shell.Appearance.ApplyCommand.Execute(null);
        Flush();
        written.Add(Save(directory, "settings-game-theme-stellar-blade.png", 1.0));

        Shell.NavigateTo(PageKey.Games);
        Shell.Games.Installed.Single(i => i.Installation.AdapterId == GameProfiles.BlackMythWukong.AdapterId).UseCommand.Execute(null);
        Resize(1280, 720);
        Flush();
        if (Shell.Appearance.SelectedTheme.Id == "imperial" || Shell.Appearance.UseThemeForGameOnly)
        {
            throw new InvalidOperationException("Wukong showed the theme kept for Stellar Blade.");
        }

        return written;
    }
}
