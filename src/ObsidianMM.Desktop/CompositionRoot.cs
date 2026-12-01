using System.IO;
using System.Net.Http;
using Microsoft.Extensions.DependencyInjection;
using ObsidianMM.Core;
using ObsidianMM.Core.Appearance;
using ObsidianMM.Core.Archives;
using ObsidianMM.Core.Classification;
using ObsidianMM.Core.Deployment;
using ObsidianMM.Core.Diagnostics;
using ObsidianMM.Core.Downloads;
using ObsidianMM.Core.Games;
using ObsidianMM.Core.Installation;
using ObsidianMM.Core.Lifecycle;
using ObsidianMM.Core.Profiles;
using ObsidianMM.Core.Storage;
using ObsidianMM.Core.Tasks;
using ObsidianMM.Core.Updates;
using ObsidianMM.Deployment;
using ObsidianMM.Desktop.Platform;
using ObsidianMM.Desktop.Themes;
using ObsidianMM.Desktop.Updates;
using ObsidianMM.Desktop.ViewModels;
using ObsidianMM.Games;
using ObsidianMM.Games.Classification;
using ObsidianMM.Games.Steam;
using ObsidianMM.Infrastructure.Archives;
using ObsidianMM.Infrastructure.Database;
using ObsidianMM.Infrastructure.Deployment;
using ObsidianMM.Infrastructure.Diagnostics;
using ObsidianMM.Infrastructure.Downloads;
using ObsidianMM.Infrastructure.Games;
using ObsidianMM.Infrastructure.Installation;
using ObsidianMM.Infrastructure.Security;
using ObsidianMM.Infrastructure.Settings;
using ObsidianMM.Infrastructure.Storage;
using ObsidianMM.Providers.Downloads;
using ObsidianMM.Providers.Nexus;

namespace ObsidianMM.Desktop;

/// <summary>How the app is composed for this run.</summary>
/// <param name="Paths">State and library folders.</param>
/// <param name="SettingsDirectory">Folder for appearance.json.</param>
/// <param name="Detectors">Game detectors. Empty for CI checks so nothing on the runner is scanned.</param>
/// <param name="Scanner">Malware scanner for staged archives. A no-op scanner for CI checks.</param>
internal sealed record AppEnvironment(StoragePaths Paths, string SettingsDirectory, IReadOnlyList<IGameDetector> Detectors, IMalwareScanner Scanner)
{
    /// <summary>Whether the Nexus page may read or change the per-user nxm:// handler. Off for CI checks.</summary>
    public bool ManageProtocol { get; init; }

    /// <summary>The user's local application data folder, used to find save games. A scratch folder in CI checks.</summary>
    public string LocalAppData { get; init; } = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
}

/// <summary>What startup recovery found, shown in the Diagnostics panel.</summary>
internal sealed class StartupStatus
{
    public string DiagnosticsText { get; private set; } = "No interrupted changes found at startup. Use Check files on My Mods to compare installed mods with the game folder.";

    public bool NeedsAttention { get; private set; }

    public void Apply(RecoveryReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        NeedsAttention = report.NeedsAttention;
        if (report.NeedsAttention)
        {
            DiagnosticsText = $"An interrupted change could not be undone automatically ({report.Blocked}). Changes to that game are locked until it is reviewed.";
        }
        else if (report.RolledBack + report.RolledForward > 0)
        {
            DiagnosticsText = $"Recovered after an interruption: {report.RolledBack} change(s) undone, {report.RolledForward} completed. Game folders match their records.";
        }
    }
}

/// <summary>
/// The single place where services are wired together.
/// </summary>
internal static class CompositionRoot
{
    public static ServiceProvider Build(AppEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(environment);
        var services = new ServiceCollection();

        services.AddSingleton(environment.Paths);
        services.AddSingleton<IAppearanceSettingsStore>(_ => new JsonAppearanceSettingsStore(environment.SettingsDirectory));
        services.AddSingleton<IThemeApplier, ThemeService>();

        services.AddSingleton(_ => new ObsidianDatabase(environment.Paths.DatabasePath, environment.Paths.DatabaseBackupsDirectory));
        services.AddSingleton<IContentLibrary>(sp => new FileContentLibrary(sp.GetRequiredService<StoragePaths>()));
        services.AddSingleton<ITaskQueue>(sp => new SqliteTaskQueue(sp.GetRequiredService<ObsidianDatabase>()));
        services.AddSingleton<IGameRepository>(sp => new SqliteGameRepository(sp.GetRequiredService<ObsidianDatabase>()));
        services.AddSingleton<IActiveGameStore>(sp => new SqliteActiveGameStore(sp.GetRequiredService<ObsidianDatabase>()));
        services.AddSingleton(_ => new GameScanner(environment.Detectors));
        services.AddSingleton<IFolderPicker, WpfFolderPicker>();
        services.AddSingleton<IFilePicker, WpfFilePicker>();
        services.AddSingleton<ISaveFilePicker, WpfSaveFilePicker>();
        services.AddSingleton(environment.Scanner);
        services.AddSingleton<IArchiveStager>(sp => new ArchiveStager(sp.GetRequiredService<StoragePaths>(), sp.GetRequiredService<IMalwareScanner>()));

        services.AddSingleton<IDeploymentStore>(sp => new SqliteDeploymentStore(sp.GetRequiredService<ObsidianDatabase>()));
        services.AddSingleton<IGameRunningProbe>(_ => new ProcessGameRunningProbe(GameProfiles.All.SelectMany(p => p.ProcessNames)));
        services.AddSingleton(sp => new DeploymentCoordinator(
            sp.GetRequiredService<IDeploymentStore>(),
            new DeploymentJournal(environment.Paths.JournalDirectory),
            environment.Paths.BackupsDirectory,
            Path.Combine(environment.Paths.StateRoot, "locks"),
            sp.GetRequiredService<IGameRunningProbe>()));
        services.AddSingleton<StartupStatus>();
        services.AddSingleton<IAppLog>(_ => new FileAppLog(environment.Paths.LogsDirectory));
        services.AddSingleton<ISaveSnapshotStore>(sp => new SqliteSaveSnapshotStore(sp.GetRequiredService<ObsidianDatabase>()));
        services.AddSingleton<ISaveBackups>(sp => new SaveBackupService(
            sp.GetRequiredService<ISaveSnapshotStore>(),
            environment.Paths,
            sp.GetRequiredService<IGameRunningProbe>(),
            GameProfiles.Find,
            environment.LocalAppData,
            sp.GetRequiredService<IAppLog>()));
        services.AddSingleton<IArchiveUsage>(sp => new SqliteArchiveUsage(sp.GetRequiredService<ObsidianDatabase>()));
        services.AddSingleton<IStorageManager>(sp => new StorageManager(environment.Paths, sp.GetRequiredService<IArchiveUsage>(), sp.GetRequiredService<IAppLog>()));
        services.AddSingleton<IShellActions, ShellActions>();
        services.AddSingleton<IPackageClassifier, UnrealPackageClassifier>();
        services.AddSingleton(sp => new ConflictScanner(sp.GetRequiredService<IDeploymentStore>()));
        services.AddSingleton<IModRepository>(sp => new SqliteModRepository(sp.GetRequiredService<ObsidianDatabase>()));
        services.AddSingleton<IInstallSettingsStore>(sp => new SqliteInstallSettingsStore(sp.GetRequiredService<ObsidianDatabase>()));
        services.AddSingleton<ISecretStore>(sp => new DpapiSecretStore(sp.GetRequiredService<StoragePaths>().SecretsDirectory));
        services.AddSingleton<IDownloadJobStore>(sp => new SqliteDownloadJobStore(sp.GetRequiredService<ObsidianDatabase>()));
        services.AddSingleton(_ => new HttpClient(new SocketsHttpHandler
        {
            AllowAutoRedirect = false, // Redirects are handled by hand so keys never leave api.nexusmods.com.
            AutomaticDecompression = System.Net.DecompressionMethods.All,
            ConnectTimeout = TimeSpan.FromSeconds(15),
            UseCookies = false,
        })
        {
            Timeout = TimeSpan.FromMinutes(30),
        });
        services.AddSingleton(sp => new NexusApiClient(sp.GetRequiredService<HttpClient>(), AppInfo.Version));
        services.AddSingleton<INexus>(sp => new NexusService(
            sp.GetRequiredService<NexusApiClient>(),
            new SafeDownloader(sp.GetRequiredService<HttpClient>(), SafeDownloader.NexusHosts, 8L * 1024 * 1024 * 1024),
            sp.GetRequiredService<ISecretStore>(),
            sp.GetRequiredService<IContentLibrary>(),
            sp.GetRequiredService<IDownloadJobStore>(),
            sp.GetRequiredService<StoragePaths>(),
            domain => GameProfiles.FindByNexusDomain(domain) is not null));
        services.AddSingleton<IDownloadQueue>(sp => new NexusDownloadQueue(
            sp.GetRequiredService<INexus>(),
            sp.GetRequiredService<IDownloadJobStore>(),
            sp.GetRequiredService<IContentLibrary>(),
            sp.GetRequiredService<StoragePaths>()));
        services.AddSingleton<IWatchedFolderStore>(sp => new SqliteWatchedFolderStore(sp.GetRequiredService<ObsidianDatabase>()));
        services.AddSingleton(sp => new DownloadFolderWatcher(
            sp.GetRequiredService<IWatchedFolderStore>(),
            sp.GetRequiredService<IContentLibrary>(),
            sp.GetRequiredService<StoragePaths>()));
        services.AddSingleton<IDownloadFolderScanner>(sp => sp.GetRequiredService<DownloadFolderWatcher>());
        services.AddSingleton(sp => new DownloadsViewModel(
            sp.GetRequiredService<IDownloadQueue>(),
            sp.GetRequiredService<IWatchedFolderStore>(),
            sp.GetRequiredService<IDownloadFolderScanner>(),
            sp.GetRequiredService<IFolderPicker>(),
            action => System.Windows.Application.Current?.Dispatcher.BeginInvoke(action)));
        services.AddSingleton(sp => new NexusViewModel(
            sp.GetRequiredService<INexus>(),
            sp.GetRequiredService<IDownloadQueue>(),
            environment.ManageProtocol ? new WindowsNxmProtocolRegistration(Environment.ProcessPath ?? "ObsidianMM.exe") : null,
            sp.GetRequiredService<IUrlOpener>()));
        services.AddSingleton<IGameBuildReader, SteamBuildReader>();
        services.AddSingleton<IGameVerificationStore>(sp => new SqliteGameVerificationStore(sp.GetRequiredService<ObsidianDatabase>()));
        services.AddSingleton<IGameVerification>(sp => new GameVerificationService(
            sp.GetRequiredService<DeploymentCoordinator>(),
            sp.GetRequiredService<IContentLibrary>(),
            sp.GetRequiredService<IModRepository>(),
            sp.GetRequiredService<IGameVerificationStore>(),
            sp.GetRequiredService<IGameRunningProbe>(),
            sp.GetRequiredService<IGameBuildReader>(),
            sp.GetRequiredService<StoragePaths>(),
            GameProfiles.Find));
        services.AddSingleton(sp => new SqliteProfileStore(sp.GetRequiredService<ObsidianDatabase>()));
        services.AddSingleton<IProfileStore>(sp => sp.GetRequiredService<SqliteProfileStore>());
        services.AddSingleton<IModRelationStore>(sp => sp.GetRequiredService<SqliteProfileStore>());
        services.AddSingleton<IProfileTransfer>(sp => new ProfileTransfer(
            sp.GetRequiredService<IProfileStore>(),
            sp.GetRequiredService<IModRepository>(),
            sp.GetRequiredService<IModRelationStore>(),
            sp.GetRequiredService<IProviderLinkStore>()));
        services.AddSingleton(sp => new SqliteUpdateStore(sp.GetRequiredService<ObsidianDatabase>()));
        services.AddSingleton<IProviderLinkStore>(sp => sp.GetRequiredService<SqliteUpdateStore>());
        services.AddSingleton<ICompatibilityStore>(sp => sp.GetRequiredService<SqliteUpdateStore>());
        services.AddSingleton<IUpdateSettingsStore>(sp => sp.GetRequiredService<SqliteUpdateStore>());
        services.AddSingleton(sp => new NexusUpdateChecker(
            sp.GetRequiredService<NexusApiClient>(),
            sp.GetRequiredService<ISecretStore>(),
            sp.GetRequiredService<IProviderLinkStore>(),
            sp.GetRequiredService<IUpdateSettingsStore>()));
        services.AddSingleton<IModUpdates>(sp => new ModUpdates(
            sp.GetRequiredService<IProviderLinkStore>(),
            sp.GetRequiredService<ICompatibilityStore>(),
            sp.GetRequiredService<IUpdateSettingsStore>(),
            sp.GetRequiredService<NexusUpdateChecker>(),
            sp.GetRequiredService<IDownloadQueue>()));
        services.AddSingleton<IUrlOpener, ShellUrlOpener>();
        services.AddSingleton<ILifecycleHistory>(sp => new SqliteLifecycleHistory(sp.GetRequiredService<ObsidianDatabase>()));
        services.AddSingleton<IModLifecycle>(sp => new ModLifecycleService(
            sp.GetRequiredService<IContentLibrary>(),
            sp.GetRequiredService<IArchiveStager>(),
            sp.GetRequiredService<DeploymentCoordinator>(),
            sp.GetRequiredService<IModRepository>(),
            sp.GetRequiredService<ILifecycleHistory>(),
            sp.GetRequiredService<StoragePaths>(),
            sp.GetRequiredService<IProviderLinkStore>(),
            sp.GetRequiredService<IModRelationStore>(),
            sp.GetRequiredService<IProfileStore>()));
        services.AddSingleton<IInstallService>(sp => new InstallService(
            sp.GetRequiredService<IContentLibrary>(),
            sp.GetRequiredService<IArchiveStager>(),
            sp.GetRequiredService<IPackageClassifier>(),
            sp.GetRequiredService<DeploymentCoordinator>(),
            sp.GetRequiredService<ConflictScanner>(),
            sp.GetRequiredService<IModRepository>(),
            sp.GetRequiredService<IInstallSettingsStore>(),
            sp.GetRequiredService<StoragePaths>(),
            sp.GetRequiredService<ILifecycleHistory>(),
            sp.GetRequiredService<IProviderLinkStore>()));

        services.AddSingleton<TaskCenterViewModel>();
        services.AddSingleton<AppearanceViewModel>();
        services.AddSingleton(sp => new GamesViewModel(
            sp.GetRequiredService<IGameRepository>(),
            sp.GetRequiredService<GameScanner>(),
            sp.GetRequiredService<IFolderPicker>(),
            activeStore: sp.GetRequiredService<IActiveGameStore>()));
        services.AddSingleton<IActiveGame>(sp => sp.GetRequiredService<GamesViewModel>());
        services.AddSingleton<MyModsViewModel>();
        services.AddSingleton<IModDoctor>(sp => new ModDoctor(
            sp.GetRequiredService<IModLifecycle>(),
            sp.GetRequiredService<IModRepository>(),
            sp.GetRequiredService<IDeploymentStore>(),
            sp.GetRequiredService<IGameRunningProbe>(),
            environment.Paths,
            sp.GetRequiredService<IModRelationStore>(),
            sp.GetRequiredService<ICompatibilityStore>(),
            sp.GetRequiredService<IDownloadJobStore>(),
            sp.GetRequiredService<ISaveBackups>()));
        services.AddSingleton(sp => new BackupsViewModel(sp.GetRequiredService<IActiveGame>(), sp.GetRequiredService<ISaveBackups>()));
        services.AddSingleton(sp => new DiagnosticsViewModel(
            sp.GetRequiredService<IActiveGame>(),
            sp.GetRequiredService<MyModsViewModel>(),
            sp.GetRequiredService<IModDoctor>(),
            sp.GetRequiredService<IGameRunningProbe>(),
            sp.GetRequiredService<IShellActions>(),
            sp.GetRequiredService<IStorageManager>(),
            sp.GetRequiredService<IAppLog>(),
            sp.GetRequiredService<ISaveFilePicker>(),
            GameProfiles.Find,
            sp.GetRequiredService<ISaveBackups>(),
            sp.GetRequiredService<StartupStatus>().DiagnosticsText));
        services.AddSingleton(sp => new ProfilesViewModel(
            sp.GetRequiredService<IActiveGame>(),
            sp.GetRequiredService<IProfileStore>(),
            sp.GetRequiredService<IModRelationStore>(),
            sp.GetRequiredService<IProfileTransfer>(),
            sp.GetRequiredService<IModLifecycle>(),
            sp.GetRequiredService<IModRepository>(),
            sp.GetRequiredService<MyModsViewModel>(),
            sp.GetRequiredService<IFilePicker>(),
            sp.GetRequiredService<ISaveFilePicker>()));
        services.AddSingleton(sp => new FrameworksViewModel(
            sp.GetRequiredService<IActiveGame>(),
            sp.GetRequiredService<IModRepository>(),
            sp.GetRequiredService<MyModsViewModel>(),
            GameProfiles.Find,
            sp.GetRequiredService<IUrlOpener>()));
        services.AddSingleton(sp =>
        {
            var shell = ActivatorUtilities.CreateInstance<ShellViewModel>(sp);
            var status = sp.GetRequiredService<StartupStatus>();
            shell.DiagnosticsText = status.DiagnosticsText;
            shell.DiagnosticsNeedAttention = status.NeedsAttention;
            return shell;
        });
        services.AddTransient<MainWindow>();

        return services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true,
        });
    }

    /// <summary>Runs migrations, cleanup and task reconciliation before any view model touches storage.</summary>
    public static StorageStartupReport InitializeStorage(IServiceProvider services)
    {
        var report = StorageBootstrapper.Initialize(
            services.GetRequiredService<StoragePaths>(),
            services.GetRequiredService<ObsidianDatabase>(),
            services.GetRequiredService<IContentLibrary>(),
            services.GetRequiredService<ITaskQueue>());

        // Staging folders left by a crash are only ever temporary copies; remove the ones this app created.
        services.GetRequiredService<IArchiveStager>().ReconcileAbandoned();

        // Finish or undo any game-folder change interrupted by a crash, before anything else can touch a game.
        var recovery = services.GetRequiredService<DeploymentCoordinator>().Recover();
        services.GetRequiredService<StartupStatus>().Apply(recovery);
        services.GetRequiredService<IAppLog>().Write(recovery.NeedsAttention ? LogLevel.Error : LogLevel.Info, "recovery",
            services.GetRequiredService<StartupStatus>().DiagnosticsText);

        // Install previews register their mod as "pending" until installed or cancelled; drop any a crash left behind.
        services.GetRequiredService<IModRepository>().CleanupOrphans();

        // Downloads cut off by closing the app wait for a fresh link; their partial files are kept for a validated resume.
        services.GetRequiredService<IDownloadJobStore>().ReconcileAfterRestart();
        return report;
    }
}
