using Microsoft.Extensions.DependencyInjection;
using ObsidianMM.Core.Archives;
using ObsidianMM.Core.Diagnostics;
using ObsidianMM.Core.Storage;
using ObsidianMM.Core.Tasks;
using ObsidianMM.Desktop.Platform;
using ObsidianMM.Infrastructure.Archives;
using ObsidianMM.Infrastructure.Database;
using ObsidianMM.Infrastructure.Security;
using ObsidianMM.Infrastructure.Storage;

namespace ObsidianMM.Desktop.Composition;

/// <summary>The database, the immutable content library, the task queue, archive staging and storage clean-up.</summary>
internal static class StorageServices
{
    public static IServiceCollection AddStorage(this IServiceCollection services, AppEnvironment environment)
    {
        services.AddSingleton(_ => new ObsidianDatabase(environment.Paths.DatabasePath, environment.Paths.DatabaseBackupsDirectory));
        services.AddSingleton<IContentLibrary>(sp => new FileContentLibrary(sp.GetRequiredService<StoragePaths>()));
        services.AddSingleton<ITaskQueue>(sp => new SqliteTaskQueue(sp.GetRequiredService<ObsidianDatabase>()));
        services.AddSingleton(environment.Scanner);
        services.AddSingleton<IArchiveStager>(sp => new ArchiveStager(sp.GetRequiredService<StoragePaths>(), sp.GetRequiredService<IMalwareScanner>(),
            extract: environment.UseArchiveWorker
                ? (request, cancellationToken) => ArchiveWorker.ExtractAsync(request, cancellationToken, sp.GetRequiredService<IAppLog>())
                : null));
        services.AddSingleton<IArchiveUsage>(sp => new SqliteArchiveUsage(sp.GetRequiredService<ObsidianDatabase>()));
        services.AddSingleton<ISecretStore>(sp => new DpapiSecretStore(sp.GetRequiredService<StoragePaths>().SecretsDirectory));
        return services;
    }
}
