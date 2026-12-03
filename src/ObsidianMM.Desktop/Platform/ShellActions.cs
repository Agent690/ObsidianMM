using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using ObsidianMM.Core.Games;
using ObsidianMM.Desktop.ViewModels;

namespace ObsidianMM.Desktop.Platform;

/// <summary>
/// Starts the game the way its launcher would (Steam installs through <c>steam://rungameid</c>, others through the game's
/// executable) and opens folders in Explorer. These actions and clipboard copies follow an explicit user click.
/// </summary>
public sealed class ShellActions : IShellActions
{
    public string? LaunchGame(KnownInstallation installation, GameProfile profile)
    {
        ArgumentNullException.ThrowIfNull(installation);
        ArgumentNullException.ThrowIfNull(profile);
        try
        {
            if (installation.Source == DetectionSource.Steam && profile.SteamAppId is int appId)
            {
                using var steam = Process.Start(new ProcessStartInfo(string.Create(CultureInfo.InvariantCulture, $"steam://rungameid/{appId}")) { UseShellExecute = true });
                return null;
            }

            var exe = profile.RequiredFiles.FirstOrDefault(f => f.EndsWith(".exe", StringComparison.OrdinalIgnoreCase));
            var path = exe is null ? null : Path.Combine(installation.RootPath, exe.Replace('\\', Path.DirectorySeparatorChar));
            if (path is null || !File.Exists(path))
            {
                return "The game executable was not found, so the game was not started.";
            }

            using var game = Process.Start(new ProcessStartInfo(path) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(path)! });
            return null;
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or IOException)
        {
            return "The game could not be started: " + ex.Message;
        }
    }

    public void CopyText(string text) => Clipboard.SetText(text);

    public void OpenFolder(string path)
    {
        if (Directory.Exists(path))
        {
            using var _ = Process.Start(new ProcessStartInfo("explorer.exe") { ArgumentList = { path }, UseShellExecute = false });
        }
    }
}
