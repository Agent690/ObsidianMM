using System.Xml.Linq;

namespace ObsidianMM.Integration.Tests;

/// <summary>
/// Owner's build 14 screenshot (Frameworks, 2560 px wide): the page title sat at the left but the cards were centred,
/// because the page's content had a MaxWidth and no alignment. Every page keeps its content under its title.
/// </summary>
public class PageAlignmentXamlTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

    public static TheoryData<string> Views() =>
        new(Directory.GetFiles(Path.Combine(FindRepositoryRoot(), "src", "ObsidianMM.Desktop", "Views"), "*View.xaml").Select(Path.GetFileName)!);

    [Theory]
    [MemberData(nameof(Views))]
    public void Width_capped_page_content_stays_under_the_page_title(string view)
    {
        var doc = XDocument.Load(Path.Combine(FindRepositoryRoot(), "src", "ObsidianMM.Desktop", "Views", view));
        // Grid column and row definitions take a MaxWidth but have no alignment; the grid holding them is checked instead.
        var capped = doc.Descendants().Where(e => e.Name.Namespace == Presentation
            && e.Name.LocalName is not ("ColumnDefinition" or "RowDefinition")
            && int.TryParse((string?)e.Attribute("MaxWidth"), out var width) && width >= 900).ToList();

        Assert.All(capped, e => Assert.Equal("Left", (string?)e.Attribute("HorizontalAlignment")));
    }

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
