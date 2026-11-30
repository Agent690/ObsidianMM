using System.Diagnostics;
using ObsidianMM.Desktop.ViewModels;

namespace ObsidianMM.Desktop.Platform;

/// <summary>Opens only https://www.nexusmods.com pages in the default browser, after a user click.</summary>
public sealed class ShellUrlOpener : IUrlOpener
{
    public void Open(Uri uri)
    {
        ArgumentNullException.ThrowIfNull(uri);
        if (uri.Scheme != Uri.UriSchemeHttps || !string.Equals(uri.Host, "www.nexusmods.com", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        using var _ = Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
    }
}
