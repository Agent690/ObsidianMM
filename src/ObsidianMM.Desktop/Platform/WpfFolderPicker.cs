using Microsoft.Win32;
using ObsidianMM.Desktop.ViewModels;

namespace ObsidianMM.Desktop.Platform;

/// <summary>Standard Windows folder picker. Returns null when the user cancels.</summary>
internal sealed class WpfFolderPicker : IFolderPicker
{
    public string? PickFolder(string title)
    {
        var dialog = new OpenFolderDialog
        {
            Title = title,
            Multiselect = false,
        };

        return dialog.ShowDialog() == true ? dialog.FolderName : null;
    }
}
