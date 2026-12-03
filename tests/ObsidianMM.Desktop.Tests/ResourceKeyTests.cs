using System.IO;
using System.Text.RegularExpressions;
using ObsidianMM.Core.Appearance;
using ObsidianMM.Desktop.Themes;

namespace ObsidianMM.Desktop.Tests;

/// <summary>
/// Every {DynamicResource ...} a view uses must exist in every theme or in the shared XAML resources. WPF shows nothing
/// for a missing key: no colour, no border, no error. That hid blocking Mod Doctor findings (DangerBrush) and the borders
/// of the Diagnostics cards and log (BorderBrush).
/// </summary>
public partial class ResourceKeyTests
{
    public static TheoryData<string> ThemeIds => new(ThemeCatalog.All.Select(t => t.Id));

    [Theory]
    [MemberData(nameof(ThemeIds))]
    public void Every_dynamic_resource_a_view_uses_is_defined(string themeId)
    {
        var desktop = Path.Combine(FindRepositoryRoot(), "src", "ObsidianMM.Desktop");
        var xaml = Directory.EnumerateFiles(desktop, "*.xaml", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                        && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .ToDictionary(f => Path.GetRelativePath(desktop, f), File.ReadAllText);

        var theme = ThemeService.BuildDictionary(ThemeCatalog.Find(themeId)!.Derive(), AppearanceSettings.Default with { ThemeId = themeId });
        var defined = theme.Keys.OfType<string>()
            .Concat(xaml.Values.SelectMany(text => XamlKeys().Matches(text).Select(m => m.Groups["key"].Value)))
            .ToHashSet(StringComparer.Ordinal);

        var missing = xaml
            .SelectMany(file => DynamicResources().Matches(file.Value).Select(m => (File: file.Key, Key: m.Groups["key"].Value)))
            .Where(use => !defined.Contains(use.Key))
            .Select(use => $"{use.File}: {use.Key}")
            .Distinct()
            .ToList();

        Assert.True(missing.Count == 0, $"Theme {themeId} does not define: " + string.Join(", ", missing));
    }

    [GeneratedRegex(@"\{DynamicResource (?<key>[A-Za-z0-9_.]+)\}")]
    private static partial Regex DynamicResources();

    [GeneratedRegex("x:Key=\"(?<key>[A-Za-z0-9_.]+)\"")]
    private static partial Regex XamlKeys();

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

        throw new InvalidOperationException("Repository root not found.");
    }
}
