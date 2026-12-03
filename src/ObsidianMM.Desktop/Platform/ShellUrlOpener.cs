using System.Diagnostics;
using ObsidianMM.Desktop.ViewModels;
using ObsidianMM.Games;

namespace ObsidianMM.Desktop.Platform;

/// <summary>Opens Nexus Mods pages and the framework homepages declared by the built-in game profiles, after a user click.</summary>
public sealed class ShellUrlOpener : IUrlOpener
{
    public void Open(Uri uri)
    {
        ArgumentNullException.ThrowIfNull(uri);
        if (!IsAllowed(uri))
        {
            return;
        }

        using var _ = Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
    }

    internal static bool IsAllowed(Uri uri) =>
        uri.IsAbsoluteUri && uri.Scheme == Uri.UriSchemeHttps && uri.IsDefaultPort && uri.UserInfo.Length == 0
        && (string.Equals(uri.Host, "www.nexusmods.com", StringComparison.OrdinalIgnoreCase)
            || GameProfiles.All.SelectMany(profile => profile.Frameworks).Any(framework =>
                string.Equals(framework.Homepage, uri.AbsoluteUri, StringComparison.Ordinal)));
}
