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
    /// <summary>Nexus Mods page: not connected, so a clicked link is not downloaded and the browser is offered instead.</summary>
    private void NexusScreens(string directory, List<string> written)
    {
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

            Resize(1280, 900);
            written.Add(Save(directory, "nexus-2-link-without-account.png", 1.0));
            Resize(1280, 720);
        }
    }
}
