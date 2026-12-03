using System.Windows.Controls;
using System.Windows.Data;
using ObsidianMM.Desktop.ViewModels;

namespace ObsidianMM.Desktop.Harness;

/// <summary>Screenshot harness only: every shared control (Obsidian Glass V2, U01). Shows one input in its error state.</summary>
internal sealed partial class ControlGallery : UserControl
{
    public ControlGallery()
    {
        InitializeComponent();

        // A real binding marked invalid, so the error border shows as it would for a failed validation.
        if (ErrorInput.GetBindingExpression(TextBox.TextProperty) is { } binding)
        {
            System.Windows.Controls.Validation.MarkInvalid(binding, new ValidationError(new ExceptionValidationRule(), binding, "Name already used", null));
        }

        // U05: the Safety Confirmation as a restore and a blocked install would show it.
        ReadyConfirmation.Content = SafetyConfirmation.ForRestore("Restore \"Before the boss\"?", 3, 1, 0, []);
        RefusedConfirmation.Content = SafetyConfirmation.ForInstall("Install Cloak.zip", null, registersOnly: false,
            ["The game is running. Close it, then try again."], dryRunOnly: true);
    }
}
