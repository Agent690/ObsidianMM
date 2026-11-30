using Microsoft.Win32;
using ObsidianMM.Desktop.ViewModels;

namespace ObsidianMM.Desktop.Platform;

/// <summary>Standard Windows save-file dialog. Returns null when the user cancels. Asks before replacing a file.</summary>
internal sealed class WpfSaveFilePicker : ISaveFilePicker
{
    public string? PickSaveFile(string title, string filter, string suggestedName)
    {
        var dialog = new SaveFileDialog
        {
            Title = title,
            Filter = filter,
            FileName = suggestedName,
            OverwritePrompt = true,
            AddExtension = true,
            DereferenceLinks = false,
        };

        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }
}
