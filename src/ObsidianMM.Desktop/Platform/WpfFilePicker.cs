using Microsoft.Win32;
using ObsidianMM.Desktop.ViewModels;

namespace ObsidianMM.Desktop.Platform;

/// <summary>Standard Windows open-file dialog. Returns null when the user cancels. Never follows shortcuts.</summary>
internal sealed class WpfFilePicker : IFilePicker
{
    public string? PickFile(string title, string filter)
    {
        var dialog = new OpenFileDialog
        {
            Title = title,
            Filter = filter,
            Multiselect = false,
            CheckFileExists = true,
            DereferenceLinks = false,
        };

        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }
}
