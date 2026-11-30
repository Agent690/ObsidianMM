using System.Globalization;
using ObsidianMM.Desktop.Navigation;

namespace ObsidianMM.Desktop.ViewModels;

public sealed class PageViewModel
{
    public PageViewModel(PageDefinition definition, object? body = null)
    {
        ArgumentNullException.ThrowIfNull(definition);
        Definition = definition;
        Body = body;
    }

    public PageDefinition Definition { get; }

    /// <summary>Working content for the page. Null means the page shows its honest empty state.</summary>
    public object? Body { get; }

    public bool HasBody => Body is not null;

    public PageKey Key => Definition.Key;

    public string Title => Definition.Title;

    public string Glyph => Definition.Glyph;

    public string Summary => Definition.Summary;

    public string EmptyTitle => Definition.EmptyTitle;

    public string EmptyMessage => Definition.EmptyMessage;

    public string PlannedPhaseText =>
        string.Create(CultureInfo.InvariantCulture, $"Planned for Phase {Definition.PlannedPhase:00}");
}
