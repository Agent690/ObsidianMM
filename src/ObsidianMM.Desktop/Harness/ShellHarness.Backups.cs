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
    /// <summary>Backups (Phase 17): a fixture save is backed up, changed, and restored from a preview.</summary>
    private void BackupsScreens(string directory, List<string> written)
    {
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
        Resize(1000, 700);
        written.Add(Save(directory, "backups-3-narrow-restore-preview.png", 1.0));
        Resize(1280, 900);
        Await(() => backups.ConfirmRestoreCommand.ExecuteAsync(null));
        if (File.ReadAllText(save) != "fixture save: chapter three")
        {
            throw new InvalidOperationException("The restore did not bring the save back: " + backups.StatusText);
        }
    }
}
