using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ObsidianMM.Desktop.Navigation;

namespace ObsidianMM.Desktop.ViewModels;

/// <summary>One suggested next step on the Overview page and in the right panel's quick actions.</summary>
public sealed record OverviewStep(string Title, string Detail, string ActionText, IRelayCommand Command);

/// <summary>Placeholder until the Overview page is built.</summary>
public sealed class OverviewViewModel : ObservableObject
{
    public OverviewViewModel(IActiveGame activeGame, MyModsViewModel myMods, Action<PageKey> navigate,
        BackupsViewModel? backups = null, DiagnosticsViewModel? diagnostics = null, Func<string?>? profileName = null)
    {
        ArgumentNullException.ThrowIfNull(activeGame);
        ArgumentNullException.ThrowIfNull(myMods);
        ArgumentNullException.ThrowIfNull(navigate);
    }

    public bool HasGame => false;

    public string GameName => string.Empty;

    public string VerificationText => string.Empty;

    public string StatusText => "Game status unknown";

    public ObservableCollection<OverviewStep> Steps { get; } = [];
}
