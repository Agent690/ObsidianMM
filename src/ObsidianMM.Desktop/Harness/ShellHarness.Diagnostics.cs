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
    /// <summary>Diagnostics (Phase 17): Mod Doctor and storage on the fixture game.</summary>
    private void DiagnosticsScreens(string directory, List<string> written)
    {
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

            // Only the harness's temporary game contains this managed fixture file.
            var game = _services.GetRequiredService<IActiveGame>().ActiveInstallation!;
            var mod = Path.Combine(game.RootPath, "b1", "Content", "Paks", "~mods", "Cloak_P.pak");
            var originals = File.ReadAllBytes(mod);
            try
            {
                File.AppendAllText(mod, "fixture drift");
                Await(diagnostics.RunChecksAsync);
                if (!diagnostics.FindingGroups.Any(group => group.Rows.Any(row => row.IsBlocker)))
                {
                    throw new InvalidOperationException("Mod Doctor did not show a blocker for the changed fixture file.");
                }

                written.Add(Save(directory, "diagnostics-2-fixture-blocker.png", 1.0));
            }
            finally
            {
                File.WriteAllBytes(mod, originals);
            }

            Await(diagnostics.RunChecksAsync);
        }
    }
}
