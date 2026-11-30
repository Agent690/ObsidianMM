using ObsidianMM.Desktop.Navigation;

namespace ObsidianMM.Desktop.Tests;

public class PageCatalogTests
{
    [Fact]
    public void Has_exactly_the_ten_approved_pages_in_order()
    {
        string[] expected =
        [
            "Overview", "Games", "My Mods", "Nexus Mods", "Downloads",
            "Frameworks", "Profiles", "Backups", "Diagnostics", "Settings",
        ];

        Assert.Equal(expected, PageCatalog.All.Select(p => p.Title));
        Assert.Equal(Enum.GetValues<PageKey>().Length, PageCatalog.All.Count);
    }

    [Fact]
    public void Every_page_has_an_honest_empty_state()
    {
        foreach (var page in PageCatalog.All)
        {
            Assert.False(string.IsNullOrWhiteSpace(page.EmptyTitle), page.Title);
            Assert.False(string.IsNullOrWhiteSpace(page.EmptyMessage), page.Title);
            Assert.False(string.IsNullOrWhiteSpace(page.Glyph), page.Title);
            Assert.InRange(page.PlannedPhase, 3, 19);
        }
    }

    [Theory]
    [InlineData("verified")]
    [InlineData("safe")]
    [InlineData("protected")]
    [InlineData("installed successfully")]
    public void Empty_states_make_no_unproven_claims(string word)
    {
        foreach (var page in PageCatalog.All)
        {
            var text = $"{page.EmptyTitle} {page.EmptyMessage}";
            // "not verified" style phrasing is allowed; a bare positive claim is not.
            var claims = text.Contains(word, StringComparison.OrdinalIgnoreCase)
                && !text.Contains("not " + word, StringComparison.OrdinalIgnoreCase)
                && !text.Contains("unchecked, not " + word, StringComparison.OrdinalIgnoreCase)
                && !text.Contains("after it is " + word, StringComparison.OrdinalIgnoreCase)
                && !text.Contains("only after", StringComparison.OrdinalIgnoreCase);
            Assert.False(claims, $"{page.Title} empty state claims '{word}'.");
        }
    }

    [Fact]
    public void Get_returns_the_matching_page()
    {
        Assert.Equal("My Mods", PageCatalog.Get(PageKey.MyMods).Title);
    }
}
