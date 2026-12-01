using ObsidianMM.Core.Diagnostics;

namespace ObsidianMM.Desktop.ViewModels;

/// <summary>
/// What the My Mods child view models share (S06): the game in use, the log, and one busy flag for the whole page, so
/// only one action runs at a time and every part's buttons wait while it does.
/// </summary>
public sealed class MyModsContext(IActiveGame activeGame, IAppLog? log)
{
    private bool _isBusy;

    public IActiveGame ActiveGame { get; } = activeGame;

    public IAppLog? Log { get; } = log;

    public bool IsBusy
    {
        get => _isBusy;
        set
        {
            if (_isBusy != value)
            {
                _isBusy = value;
                BusyChanged?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    /// <summary>Raised when <see cref="IsBusy"/> changes; each part refreshes its commands.</summary>
    public event EventHandler? BusyChanged;
}
