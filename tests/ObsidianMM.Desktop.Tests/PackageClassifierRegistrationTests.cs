using System.IO;
using Microsoft.Extensions.DependencyInjection;
using ObsidianMM.Core.Archives;
using ObsidianMM.Core.Classification;
using ObsidianMM.Core.Storage;
using ObsidianMM.Desktop.Composition;
using ObsidianMM.Games.Classification;

namespace ObsidianMM.Desktop.Tests;

/// <summary>
/// A02a: the app's real mod registrations hand out <see cref="BundledPackageClassifier"/> as the one shared
/// <see cref="IPackageClassifier"/>. Only the classifier is resolved; every other service is registered lazily and is never
/// built, so no database, folder or game is touched. The temporary root below is never created.
/// </summary>
public sealed class PackageClassifierRegistrationTests
{
    [Fact]
    public void The_app_registers_the_bundled_classifier_as_a_single_instance()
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

        var services = new ServiceCollection().AddMods(environment);

        var registration = Assert.Single(services, d => d.ServiceType == typeof(IPackageClassifier));
        Assert.Equal(ServiceLifetime.Singleton, registration.Lifetime);

        using var provider = services.BuildServiceProvider();
        var first = provider.GetRequiredService<IPackageClassifier>();
        Assert.IsType<BundledPackageClassifier>(first);
        Assert.Same(first, provider.GetRequiredService<IPackageClassifier>());
        Assert.False(Directory.Exists(root));
    }

    private sealed class NoScanner : IMalwareScanner
    {
        public string Name => "none";

        public Task<ScanReport> ScanAsync(string path, CancellationToken cancellationToken) =>
            Task.FromResult(ScanReport.NotChecked("test"));
    }
}
