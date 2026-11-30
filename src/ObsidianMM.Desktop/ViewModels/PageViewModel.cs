using System.Globalization;
using ObsidianMM.Desktop.Navigation;

namespace ObsidianMM.Desktop.ViewModels;

public sealed class PageViewModel
{
    public PageViewModel(PageDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        Definition = definition;
    }

    public PageDefinition Definition { get; }

    public PageKey Key => Definition.Key;

    public string Title => Definition.Title;

    public string Glyph => Definition.Glyph;

    public string Summary => Definition.Summary;

    public string EmptyTitle => Definition.EmptyTitle;

    public string EmptyMessage => Definition.EmptyMessage;

    public string PlannedPhaseText =>
        string.Create(CultureInfo.InvariantCulture, $"Planned for Phase {Definition.PlannedPhase:00}");
}
