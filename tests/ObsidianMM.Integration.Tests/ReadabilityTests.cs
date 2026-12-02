using System.Globalization;
using System.Text.RegularExpressions;

namespace ObsidianMM.Integration.Tests;

/// <summary>
/// Guards the readability floor of the desktop interface: no text below 13 units before the interface
/// size is applied, and disabled controls that stay legible. Reads the XAML sources, so a new view can't
/// quietly bring back small or faded text.
/// </summary>
public partial class ReadabilityTests
{
    private const double MinimumFontSize = 13;
    private const double MinimumDisabledOpacity = 0.6;

    public static TheoryData<string> XamlFiles => new(
        Directory.EnumerateFiles(Path.Combine(RepositoryRoot, "src", "ObsidianMM.Desktop"), "*.xaml", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                        && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .Select(f => Path.GetRelativePath(RepositoryRoot, f))
            .Order(StringComparer.Ordinal));

    [Theory]
    [MemberData(nameof(XamlFiles))]
    public void No_text_is_smaller_than_13(string file)
    {
        var xaml = File.ReadAllText(Path.Combine(RepositoryRoot, file));

        var tooSmall = FontSizes().Matches(xaml)
            .Select(m => m.Groups["size"].Value)
            .Where(s => double.Parse(s, CultureInfo.InvariantCulture) < MinimumFontSize)
            .ToArray();

        Assert.True(tooSmall.Length == 0, $"{file} sets FontSize below {MinimumFontSize}: {string.Join(", ", tooSmall)}");
    }

    [Theory]
    [MemberData(nameof(XamlFiles))]
    public void Faded_content_stays_readable(string file)
    {
        var xaml = File.ReadAllText(Path.Combine(RepositoryRoot, file));

        var tooFaint = Opacities().Matches(xaml)
            .Select(m => m.Groups["value"].Value)
            .Where(s => double.Parse(s, CultureInfo.InvariantCulture) < MinimumDisabledOpacity)
            .ToArray();

        Assert.True(tooFaint.Length == 0, $"{file} fades content below {MinimumDisabledOpacity}: {string.Join(", ", tooFaint)}");
    }

    [Fact]
    public void The_whole_window_is_scaled_by_the_interface_size_and_text_switches_to_ideal_formatting()
    {
        var window = File.ReadAllText(Path.Combine(RepositoryRoot, "src", "ObsidianMM.Desktop", "MainWindow.xaml"));

        Assert.Contains("LayoutTransform=\"{DynamicResource UiScaleTransform}\"", window, StringComparison.Ordinal);
        Assert.Contains("TextOptions.TextFormattingMode=\"{DynamicResource UiTextFormattingMode}\"", window, StringComparison.Ordinal);
    }

    [GeneratedRegex("""FontSize="(?<size>[0-9.]+)"|Property="FontSize"\s+Value="(?<size>[0-9.]+)"|FontSize\s*=\s*(?<size>[0-9.]+)\b""")]
    private static partial Regex FontSizes();

    [GeneratedRegex("""Property="Opacity"\s+Value="(?<value>[0-9.]+)"|\bOpacity="(?<value>0?\.[0-9]+)(?=")""")]
    private static partial Regex Opacities();

    private static string RepositoryRoot { get; } = FindRepositoryRoot();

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
