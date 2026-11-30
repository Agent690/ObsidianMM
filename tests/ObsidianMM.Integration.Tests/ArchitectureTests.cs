using System.Reflection;
using System.Xml.Linq;

namespace ObsidianMM.Integration.Tests;

/// <summary>
/// Guards the layering rules in docs/DEVELOPMENT_BLUEPRINT.md section 3.
/// Project files are checked as well as compiled references, so an unused but forbidden
/// reference is still caught.
/// </summary>
public class ArchitectureTests
{
    private static readonly string[] WpfAssemblies =
    [
        "PresentationFramework",
        "PresentationCore",
        "WindowsBase",
        "System.Xaml",
    ];

    public static TheoryData<string, string[]> AllowedProjectReferences => new()
    {
        { "ObsidianMM.Core", [] },
        { "ObsidianMM.Application", ["ObsidianMM.Core"] },
        { "ObsidianMM.Infrastructure", ["ObsidianMM.Core", "ObsidianMM.Application"] },
        { "ObsidianMM.Deployment", ["ObsidianMM.Core"] },
        { "ObsidianMM.Games", ["ObsidianMM.Core"] },
        { "ObsidianMM.Providers", ["ObsidianMM.Core"] },
    };

    [Theory]
    [MemberData(nameof(AllowedProjectReferences))]
    public void Project_references_follow_the_layering(string project, string[] allowed)
    {
        var actual = ReadProjectReferences(project);

        var forbidden = actual.Except(allowed, StringComparer.Ordinal).ToArray();
        Assert.True(forbidden.Length == 0, $"{project} must not reference: {string.Join(", ", forbidden)}");
    }

    [Theory]
    [InlineData("ObsidianMM.Core")]
    [InlineData("ObsidianMM.Application")]
    [InlineData("ObsidianMM.Infrastructure")]
    [InlineData("ObsidianMM.Deployment")]
    [InlineData("ObsidianMM.Games")]
    [InlineData("ObsidianMM.Providers")]
    public void Non_desktop_projects_do_not_use_wpf(string project)
    {
        var csproj = XDocument.Load(ProjectPath(project));
        var useWpf = csproj.Descendants("UseWPF").Any(e => string.Equals(e.Value.Trim(), "true", StringComparison.OrdinalIgnoreCase));
        Assert.False(useWpf, $"{project} must not set UseWPF.");

        var assembly = Assembly.Load(project);
        var wpfRefs = assembly.GetReferencedAssemblies()
            .Select(a => a.Name ?? string.Empty)
            .Where(n => WpfAssemblies.Contains(n, StringComparer.Ordinal))
            .ToArray();
        Assert.True(wpfRefs.Length == 0, $"{project} references WPF: {string.Join(", ", wpfRefs)}");
    }

    [Fact]
    public void Core_has_no_package_references()
    {
        var csproj = XDocument.Load(ProjectPath("ObsidianMM.Core"));
        Assert.Empty(csproj.Descendants("PackageReference"));
    }

    [Fact]
    public void Package_versions_are_centrally_pinned()
    {
        foreach (var csproj in Directory.EnumerateFiles(Path.Combine(RepositoryRoot, "src"), "*.csproj", SearchOption.AllDirectories)
                     .Concat(Directory.EnumerateFiles(Path.Combine(RepositoryRoot, "tests"), "*.csproj", SearchOption.AllDirectories)))
        {
            var withVersion = XDocument.Load(csproj).Descendants("PackageReference")
                .Where(e => e.Attribute("Version") is not null || e.Attribute("VersionOverride") is not null)
                .Select(e => (string?)e.Attribute("Include"))
                .ToArray();
            Assert.True(withVersion.Length == 0, $"{Path.GetFileName(csproj)} sets package versions outside Directory.Packages.props: {string.Join(", ", withVersion)}");
        }
    }

    private static string RepositoryRoot { get; } = FindRepositoryRoot();

    private static string ProjectPath(string project) =>
        Path.Combine(RepositoryRoot, "src", project, project + ".csproj");

    private static string[] ReadProjectReferences(string project) =>
        XDocument.Load(ProjectPath(project))
            .Descendants("ProjectReference")
            .Select(e => Path.GetFileNameWithoutExtension(((string?)e.Attribute("Include") ?? string.Empty).Replace('\\', '/')))
            .ToArray();

    private static string FindRepositoryRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "ObsidianMM.slnx")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("Could not locate ObsidianMM.slnx above the test output directory.");
    }
}
