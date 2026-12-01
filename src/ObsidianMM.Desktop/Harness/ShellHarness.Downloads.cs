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
    /// <summary>Downloads page: a watched fixture folder with one finished archive, found by two bounded scans.</summary>
    private void DownloadsScreens(string directory, List<string> written, ArchiveFixtures archives)
    {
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
}
