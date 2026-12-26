using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ObsidianMM.Application.Mods;
using ObsidianMM.Core.Archives;
using ObsidianMM.Core.Classification;
using ObsidianMM.Core.Diagnostics;
using ObsidianMM.Core.Games;
using ObsidianMM.Core.Installation;
using ObsidianMM.Core.Text;
using ObsidianMM.Deployment;
using ObsidianMM.Desktop.Updates;
using ObsidianMM.Games;

namespace ObsidianMM.Desktop.ViewModels;

/// <summary>Asks the user for a file. Abstracted so view models stay testable.</summary>
public interface IFilePicker
{
    string? PickFile(string title, string filter);
}

/// <summary>
/// My Mods page. Its parts are separate view models (S06): <see cref="Check"/> (archive check), <see cref="Install"/>
/// (install preview), <see cref="Verification"/> (game verification) and <see cref="Installed"/> (the installed-mods list,
/// its lifecycle plans and updates). They share <see cref="Context"/>: the game in use, the log and one busy flag. This
/// class creates them, owns the Cancel button and resets every part when another game is chosen.
/// </summary>
public sealed class MyModsViewModel : ObservableObject
{
    public const int MaxRowsShown = ArchiveCheckViewModel.MaxRowsShown;
    public const string ArchiveFilter = ArchiveCheckViewModel.ArchiveFilter;

    public MyModsViewModel(
        IArchiveStager stager,
        IFilePicker picker,
        ArchiveClassificationQuery classificationQuery,
        IActiveGame activeGame,
        ConflictScanner? conflicts = null,
        IInstallService? installer = null,
        IInstallSettingsStore? installSettings = null,
        IModLifecycle? lifecycle = null,
        IGameVerification? verification = null,
        IModUpdates? updates = null,
        IUrlOpener? browser = null,
        IAppLog? log = null,
        IModListViewStore? listViews = null,
        ICompatibilityChecker? compatibility = null)
    {
        ArgumentNullException.ThrowIfNull(stager);
        ArgumentNullException.ThrowIfNull(picker);
        ArgumentNullException.ThrowIfNull(classificationQuery);
        ArgumentNullException.ThrowIfNull(activeGame);
        Context = new MyModsContext(activeGame, log);
        Context.BusyChanged += (_, _) => OnBusyChanged();
        Verification = new VerificationPanelViewModel(Context, verification, RefreshInstalled,
            updates is null ? null : updates.ObserveBuild);
        Check = new ArchiveCheckViewModel(Context, stager, picker, classificationQuery, conflicts, DiscardInstallPreview);
        Install = new InstallPreviewViewModel(Context, installer, installSettings, Verification, CheckedArchive, RefreshInstalled, compatibility);
        Installed = new InstalledModsViewModel(Context, lifecycle, updates, browser, Verification, listViews, compatibility, installSettings);
        CancelCommand = new RelayCommand(CancelRunning, () => IsBusy);
        activeGame.ActiveGameChanged += (_, _) => OnActiveGameChanged();
    }

    /// <summary>What the parts of this page share: the game in use, the log and the busy flag.</summary>
    public MyModsContext Context { get; }

    /// <summary>The game verification panel.</summary>
    public VerificationPanelViewModel Verification { get; }

    /// <summary>The archive check and its report.</summary>
    public ArchiveCheckViewModel Check { get; }

    /// <summary>The install preview and approval for the checked archive.</summary>
    public InstallPreviewViewModel Install { get; }

    /// <summary>The installed mods of the game in use, their lifecycle plans, versions and updates.</summary>
    public InstalledModsViewModel Installed { get; }

    /// <summary>Stops whatever is running on the page: an archive check or an install preview being prepared.</summary>
    public IRelayCommand CancelCommand { get; }

    public string Explanation =>
        "Check a mod archive first: ObsidianMM unpacks it into a private temporary folder with safety limits, scans it with "
        + "Microsoft Defender and shows what is inside. Checking never changes your archive or your game. If the active game "
        + "is supported, you can then preview the exact install and approve it.";

    /// <summary>True while anything on this page runs (shared by all parts through <see cref="Context"/>).</summary>
    public bool IsBusy => Context.IsBusy;

    private void OnBusyChanged()
    {
        OnPropertyChanged(nameof(IsBusy));
        CancelCommand.NotifyCanExecuteChanged();
    }

    /// <summary>
    /// Everything on this page that belongs to one game is dropped when another game is chosen: a pending change plan or an
    /// install preview built for the old game's folder can no longer be applied, and old results are not shown under the new name.
    /// </summary>
    private void OnActiveGameChanged()
    {
        if (Installed.TakeGameChange())
        {
            Installed.ClearPerGameState();
            Install.DiscardPreview();
            Verification.ClearPerGameState();
            Check.ReclassifyForActiveGame();
        }

        Verification.RefreshVerification();
        Installed.RefreshInstalled();
    }

    // The parts refer to each other; methods (not lambdas) keep that out of the constructor's null analysis.
    private void DiscardInstallPreview() => Install.DiscardPreview();

    private void RefreshInstalled() => Installed.RefreshInstalled();

    private string? CheckedArchive() => Check.CheckedPath;

    private void CancelRunning()
    {
        Check.CancelRunning();
        Install.CancelRunning();
    }
}
