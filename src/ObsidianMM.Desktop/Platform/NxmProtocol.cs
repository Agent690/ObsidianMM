using System.IO;
using System.Text.Json;
using Microsoft.Win32;

namespace ObsidianMM.Desktop.Platform;

/// <summary>Who opens nxm:// ("Mod Manager Download") links for the current Windows user.</summary>
public interface INxmProtocolRegistration
{
    /// <summary>The command currently registered for nxm://, or null if none.</summary>
    string? CurrentCommand();

    bool IsOurs();

    void Register();

    /// <summary>Restores the previous association only while ObsidianMM owns the registration.</summary>
    void Unregister();
}

/// <summary>
/// Per-user registration under HKCU\Software\Classes\nxm. Never touches machine-wide keys and never runs at startup on its
/// own: only when the user turns the option on or off.
/// </summary>
public sealed class WindowsNxmProtocolRegistration : INxmProtocolRegistration
{
    private const string ProtocolDescription = "URL:NXM Protocol";
    private readonly string _keyPath;
    private readonly string _backupPath;
    private string CommandPath => _keyPath + @"\shell\open\command";

    public WindowsNxmProtocolRegistration(string executablePath)
        : this(executablePath, @"Software\Classes\nxm", @"Software\ObsidianMM\NxmAssociation")
    {
    }

    internal WindowsNxmProtocolRegistration(string executablePath, string keyPath, string backupPath)
    {
        Command = $"\"{executablePath}\" \"%1\"";
        _keyPath = keyPath;
        _backupPath = backupPath;
    }

    public string Command { get; }

    public string? CurrentCommand()
    {
        using var command = Registry.CurrentUser.OpenSubKey(CommandPath);
        return command?.GetValue(null, null, RegistryValueOptions.DoNotExpandEnvironmentNames) as string;
    }

    public bool IsOurs() => string.Equals(CurrentCommand(), Command, StringComparison.OrdinalIgnoreCase);

    public void Register()
    {
        if (IsOurs())
        {
            return;
        }

        using var root = Registry.CurrentUser.CreateSubKey(_keyPath, writable: true);
        using var command = root.CreateSubKey(@"shell\open\command", writable: true);
        var previous = new PreviousAssociation(Read(root, ""), Read(root, "URL Protocol"), Read(command, ""));
        using (var backup = Registry.CurrentUser.CreateSubKey(_backupPath, writable: true))
        {
            backup.SetValue("Previous", JsonSerializer.Serialize(previous));
            backup.Flush();
        }

        root.SetValue("", ProtocolDescription);
        root.SetValue("URL Protocol", string.Empty);
        command.SetValue("", Command);
    }

    public void Unregister()
    {
        if (!IsOurs())
        {
            return;
        }

        using (var root = Registry.CurrentUser.OpenSubKey(_keyPath, writable: true)!)
        using (var command = Registry.CurrentUser.OpenSubKey(CommandPath, writable: true)!)
        using (var backup = Registry.CurrentUser.OpenSubKey(_backupPath))
        {
            if (backup?.GetValue("Previous") is string json)
            {
                PreviousAssociation previous;
                try
                {
                    previous = JsonSerializer.Deserialize<PreviousAssociation>(json) ?? throw new JsonException();
                }
                catch (JsonException ex)
                {
                    throw new IOException("The previous Mod Manager Download association could not be read.", ex);
                }

                RestoreIfUnchanged(root, "", ProtocolDescription, previous.Description);
                RestoreIfUnchanged(root, "URL Protocol", string.Empty, previous.Protocol);
                RestoreIfUnchanged(command, "", Command, previous.Command);
            }
            else
            {
                RestoreIfUnchanged(root, "", ProtocolDescription, null);
                RestoreIfUnchanged(root, "URL Protocol", string.Empty, null);
                RestoreIfUnchanged(command, "", Command, null);
            }
        }

        Registry.CurrentUser.DeleteSubKey(_backupPath, throwOnMissingSubKey: false);
        RemoveIfEmpty(CommandPath);
        RemoveIfEmpty(_keyPath + @"\shell\open");
        RemoveIfEmpty(_keyPath + @"\shell");
        RemoveIfEmpty(_keyPath);
    }

    private static SavedValue? Read(RegistryKey key, string name)
    {
        var value = key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
        return value switch
        {
            null => null,
            string text => new SavedValue(text, key.GetValueKind(name)),
            _ => throw new IOException("Windows reported an unsupported Mod Manager Download association value."),
        };
    }

    private static void RestoreIfUnchanged(RegistryKey key, string name, string ours, SavedValue? previous)
    {
        if (!string.Equals(key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames) as string, ours, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (previous is null)
        {
            key.DeleteValue(name, throwOnMissingValue: false);
        }
        else
        {
            key.SetValue(name, previous.Value, previous.Kind);
        }
    }

    private static void RemoveIfEmpty(string path)
    {
        using var key = Registry.CurrentUser.OpenSubKey(path);
        if (key is { SubKeyCount: 0, ValueCount: 0 })
        {
            Registry.CurrentUser.DeleteSubKey(path, throwOnMissingSubKey: false);
        }
    }

    private sealed record SavedValue(string Value, RegistryValueKind Kind);

    private sealed record PreviousAssociation(SavedValue? Description, SavedValue? Protocol, SavedValue? Command);
}
