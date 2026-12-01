using Microsoft.Extensions.DependencyInjection;
using ObsidianMM.Core.Archives;
using ObsidianMM.Core.Diagnostics;
using ObsidianMM.Core.Downloads;
using ObsidianMM.Core.Installation;
using ObsidianMM.Core.Storage;
using ObsidianMM.Core.Tasks;
using ObsidianMM.Deployment;
using ObsidianMM.Infrastructure.Database;
using ObsidianMM.Infrastructure.Storage;

namespace ObsidianMM.Desktop.Composition;

/// <summary>
/// The single place where services are wired together. Each area registers itself in its own file
/// (<c>*Services.cs</c> in this folder); a new feature adds its registrations there or in a new file listed below.
/// </summary>
internal static class CompositionRoot
{
    public static ServiceProvider Build(AppEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(environment);
        var services = new ServiceCollection()
            .AddPlatform(environment)
            .AddStorage(environment)
            .AddGames(environment)
            .AddMods(environment)
            .AddNexus()
            .AddViewModels(environment);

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
