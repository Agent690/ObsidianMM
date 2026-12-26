using System.IO;
using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using ObsidianMM.Application.Mods;
using ObsidianMM.Core.Archives;
using ObsidianMM.Core.Classification;
using ObsidianMM.Core.Deployment;
using ObsidianMM.Core.Installation;
using ObsidianMM.Core.Lifecycle;
using ObsidianMM.Core.Storage;
using ObsidianMM.Core.Updates;
using ObsidianMM.Deployment;
using ObsidianMM.Desktop.Composition;
using ObsidianMM.Games.Classification;

namespace ObsidianMM.Desktop.Tests;

/// <summary>
/// A02a: the app's real mod registrations hand out <see cref="BundledPackageClassifier"/> as the one shared
/// <see cref="IPackageClassifier"/>, and both real consumers (<see cref="ArchiveClassificationQuery"/> and
/// <see cref="IInstallService"/>) receive that same instance. Database-backed ports are replaced by existing test fakes or
/// by stand-ins that throw if called, so no database, folder, game or save is touched. The temporary root below is never
/// created.
/// </summary>
public sealed class PackageClassifierRegistrationTests
{
    [Fact]
    public void The_app_registers_the_bundled_classifier_as_a_single_instance()
    {
        var (root, _, services) = AppModServices();

        var registration = Assert.Single(services, d => d.ServiceType == typeof(IPackageClassifier));
        Assert.Equal(ServiceLifetime.Singleton, registration.Lifetime);

        using var provider = services.BuildServiceProvider();
        var first = provider.GetRequiredService<IPackageClassifier>();
        Assert.IsType<BundledPackageClassifier>(first);
        Assert.Same(first, provider.GetRequiredService<IPackageClassifier>());
        Assert.False(Directory.Exists(root));
    }

    [Fact]
    public void The_archive_query_and_the_install_service_share_the_one_dispatcher()
    {
        var (root, environment, services) = AppModServices();
        var untouched = new List<string>();
        services.AddSingleton(Untouched<IContentLibrary>(untouched));
        services.AddSingleton(Untouched<IProviderLinkStore>(untouched));
        services.AddSingleton(Untouched<ILifecycleHistory>(untouched));
        services.AddSingleton(Untouched<IDeploymentStore>(untouched));
        services.AddSingleton(Untouched<IGameRunningProbe>(untouched));
        services.AddSingleton<IArchiveStager>(new FakeStager());
        services.AddSingleton<IModRepository>(new FrameworkDownloadTests.FakeMods());
        services.AddSingleton<IInstallSettingsStore>(new InstallFlowTests.FakeInstallSettings());
        services.AddSingleton(environment.Paths);

        using var provider = services.BuildServiceProvider();
        var dispatcher = provider.GetRequiredService<IPackageClassifier>();
        var query = provider.GetRequiredService<ArchiveClassificationQuery>();
        var install = provider.GetRequiredService<IInstallService>();

        Assert.IsType<BundledPackageClassifier>(dispatcher);
        Assert.IsType<InstallService>(install);
        Assert.Same(dispatcher, ClassifierHeldBy(query));
        Assert.Same(dispatcher, ClassifierHeldBy(install));
        Assert.Same(query, provider.GetRequiredService<ArchiveClassificationQuery>());
        Assert.Same(install, provider.GetRequiredService<IInstallService>());
        Assert.Empty(untouched);
        Assert.False(Directory.Exists(root));
    }

    private static (string Root, AppEnvironment Environment, IServiceCollection Services) AppModServices()
    {
        var root = Path.Combine(Path.GetTempPath(), "ObsidianMM-tests-" + Guid.NewGuid().ToString("N"));
        var environment = new AppEnvironment(
            StoragePaths.Create(Path.Combine(root, "State"), Path.Combine(root, "Library")),
            Path.Combine(root, "Settings"),
            [],
            new NoScanner())
        {
            LocalAppData = Path.Combine(root, "LocalAppData"),
        };

        return (root, environment, new ServiceCollection().AddMods(environment));
    }

    /// <summary>
    /// Reads the one classifier a consumer captured. Reflection only, because neither consumer exposes it; the production
    /// API stays unchanged.
    /// </summary>
    private static object? ClassifierHeldBy(object consumer)
    {
        var field = Assert.Single(
            consumer.GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic),
            f => f.FieldType == typeof(IPackageClassifier));
        return field.GetValue(consumer);
    }

    private static T Untouched<T>(List<string> calls)
        where T : class
    {
        var proxy = DispatchProxy.Create<T, UntouchedPort>();
        ((UntouchedPort)(object)proxy).Calls = calls;
        return proxy;
    }

    /// <summary>A port the test must never use. Every call is recorded and then refused.</summary>
    private class UntouchedPort : DispatchProxy
    {
        public List<string> Calls { get; set; } = [];

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            Calls.Add(targetMethod?.Name ?? "?");
            throw new InvalidOperationException("This port must not be used while wiring the classifier.");
        }
    }

    private sealed class NoScanner : IMalwareScanner
    {
        public string Name => "none";

        public Task<ScanReport> ScanAsync(string path, CancellationToken cancellationToken) =>
            Task.FromResult(ScanReport.NotChecked("test"));
    }
}
