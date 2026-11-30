using Microsoft.Win32;

namespace ObsidianMM.Desktop.Platform;

/// <summary>Who opens nxm:// ("Mod Manager Download") links for the current Windows user.</summary>
public interface INxmProtocolRegistration
{
    /// <summary>The command currently registered for nxm://, or null if none.</summary>
    string? CurrentCommand();

    bool IsOurs();

    void Register();

    /// <summary>Removes the registration only if it points to ObsidianMM; another manager's registration is left alone.</summary>
    void Unregister();
}

/// <summary>
/// Per-user registration under HKCU\Software\Classes\nxm. Never touches machine-wide keys and never runs at startup on its
/// own: only when the user turns the option on or off.
/// </summary>
public sealed class WindowsNxmProtocolRegistration(string executablePath) : INxmProtocolRegistration
{
    private const string KeyPath = @"Software\Classes\nxm";

    public string Command => $"\"{executablePath}\" \"%1\"";

    public string? CurrentCommand()
    {
        using var command = Registry.CurrentUser.OpenSubKey(KeyPath + @"\shell\open\command");
        return command?.GetValue(null) as string;
    }

    public bool IsOurs() => string.Equals(CurrentCommand(), Command, StringComparison.OrdinalIgnoreCase);

    public void Register()
    {
        using var root = Registry.CurrentUser.CreateSubKey(KeyPath, writable: true);
        root.SetValue(null, "URL:NXM Protocol");
        root.SetValue("URL Protocol", string.Empty);
        using var command = root.CreateSubKey(@"shell\open\command", writable: true);
        command.SetValue(null, Command);
    }

    public void Unregister()
    {
        if (IsOurs())
        {
            Registry.CurrentUser.DeleteSubKeyTree(KeyPath, throwOnMissingSubKey: false);
        }
    }
}
