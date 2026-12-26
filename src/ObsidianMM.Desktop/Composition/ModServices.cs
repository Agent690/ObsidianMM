using System.IO;
using Microsoft.Extensions.DependencyInjection;
using ObsidianMM.Application.Mods;
using ObsidianMM.Core.Archives;
using ObsidianMM.Core.Classification;
using ObsidianMM.Core.Compatibility;
using ObsidianMM.Core.Deployment;
using ObsidianMM.Core.Diagnostics;
using ObsidianMM.Core.Downloads;
using ObsidianMM.Core.Installation;
using ObsidianMM.Core.Lifecycle;
using ObsidianMM.Core.Profiles;
using ObsidianMM.Core.Storage;
using ObsidianMM.Core.Updates;
using ObsidianMM.Deployment;
using ObsidianMM.Games;
using ObsidianMM.Games.Classification;
using ObsidianMM.Infrastructure.Database;
using ObsidianMM.Infrastructure.Deployment;
using ObsidianMM.Infrastructure.Diagnostics;
using ObsidianMM.Infrastructure.Installation;

namespace ObsidianMM.Desktop.Composition;

/// <summary>Classification, the deployment coordinator, installs, lifecycle, profiles, save backups and Mod Doctor.</summary>
internal static class ModServices
{
    public static IServiceCollection AddMods(this IServiceCollection services, AppEnvironment environment)
    {
        services.AddSingleton<IDeploymentStore>(sp => new SqliteDeploymentStore(sp.GetRequiredService<ObsidianDatabase>()));
        services.AddSingleton(sp => new DeploymentCoordinator(
            sp.GetRequiredService<IDeploymentStore>(),
            new DeploymentJournal(environment.Paths.JournalDirectory),
            environment.Paths.BackupsDirectory,
            Path.Combine(environment.Paths.StateRoot, "locks"),
            sp.GetRequiredService<IGameRunningProbe>()));
        services.AddSingleton<StartupStatus>();
        services.AddSingleton<ISaveSnapshotStore>(sp => new SqliteSaveSnapshotStore(sp.GetRequiredService<ObsidianDatabase>()));
        services.AddSingleton<ISaveBackups>(sp => new SaveBackupService(
            sp.GetRequiredService<ISaveSnapshotStore>(),
            environment.Paths,
            sp.GetRequiredService<IGameRunningProbe>(),
            GameProfiles.Find,
            environment.LocalAppData,
            sp.GetRequiredService<IAppLog>()));
        services.AddSingleton<IPackageClassifier, BundledPackageClassifier>();
        services.AddSingleton(sp => new ArchiveClassificationQuery(sp.GetRequiredService<IPackageClassifier>(), GameProfiles.All));
        services.AddSingleton(sp => new ConflictScanner(sp.GetRequiredService<IDeploymentStore>()));
        services.AddSingleton<IModRepository>(sp => new SqliteModRepository(sp.GetRequiredService<ObsidianDatabase>()));
        services.AddSingleton<IInstallSettingsStore>(sp => new SqliteInstallSettingsStore(sp.GetRequiredService<ObsidianDatabase>()));
        services.AddSingleton(sp => new SqliteProfileStore(sp.GetRequiredService<ObsidianDatabase>()));
        services.AddSingleton<IProfileStore>(sp => sp.GetRequiredService<SqliteProfileStore>());
        services.AddSingleton<IModRelationStore>(sp => sp.GetRequiredService<SqliteProfileStore>());
        services.AddSingleton<IProfileTransfer>(sp => new ProfileTransfer(
            sp.GetRequiredService<IProfileStore>(),
            sp.GetRequiredService<IModRepository>(),
            sp.GetRequiredService<IModRelationStore>(),
            sp.GetRequiredService<IProviderLinkStore>()));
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
        services.AddSingleton<ISystemFacts, WindowsSystemFacts>();
        services.AddSingleton<ICompatibilityChecker>(sp => new CompatibilityChecker(
            sp.GetRequiredService<IModRepository>(),
            sp.GetRequiredService<IModLifecycle>(),
            sp.GetRequiredService<ISystemFacts>(),
            sp.GetRequiredService<ICompatibilityStore>(),
            sp.GetRequiredService<IModRelationStore>()));
        services.AddSingleton<IModDoctor>(sp => new ModDoctor(
            sp.GetRequiredService<IModLifecycle>(),
            sp.GetRequiredService<IModRepository>(),
            sp.GetRequiredService<IDeploymentStore>(),
            sp.GetRequiredService<IGameRunningProbe>(),
            environment.Paths,
            sp.GetRequiredService<IModRelationStore>(),
            sp.GetRequiredService<ICompatibilityStore>(),
            sp.GetRequiredService<IDownloadJobStore>(),
            sp.GetRequiredService<ISaveBackups>(),
            checker: sp.GetRequiredService<ICompatibilityChecker>()));
        return services;
    }
}
