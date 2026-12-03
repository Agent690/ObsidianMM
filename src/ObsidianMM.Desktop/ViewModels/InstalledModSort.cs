using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ObsidianMM.Desktop.ViewModels;

/// <summary>The order the My Mods list is shown in. Display only: the load order the game uses never changes.</summary>
public enum InstalledModSort
{
    LoadOrder,
    Name,
    EnabledFirst,
    UpdatesFirst,
}

/// <summary>One sort chip above the installed list.</summary>
public sealed class InstalledModSortOption : ObservableObject
{
    private bool _isSelected;

    public InstalledModSortOption(InstalledModSort sort, string label, IRelayCommand select)
    {
        Sort = sort;
        Label = label;
        SelectCommand = select;
    }

    public InstalledModSort Sort { get; }

    public string Label { get; }

    /// <summary>What a screen reader says, for example "Sort by name".</summary>
    public string AccessibleName => "Sort by " + Label.ToLowerInvariant();

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    public IRelayCommand SelectCommand { get; }
}

/// <summary>How each sort orders rows. Every sort is stable, so load order decides ties.</summary>
public static class InstalledModSorts
{
    public static string Label(this InstalledModSort sort) => sort switch
    {
        InstalledModSort.Name => "Name",
        InstalledModSort.EnabledFirst => "Enabled first",
        InstalledModSort.UpdatesFirst => "Updates first",
        _ => "Load order",
    };

    public static IEnumerable<InstalledModRow> Apply(this InstalledModSort sort, IEnumerable<InstalledModRow> rows) => sort switch
    {
        InstalledModSort.Name => rows.OrderBy(r => r.Mod.Name, StringComparer.CurrentCultureIgnoreCase),
        InstalledModSort.EnabledFirst => rows.OrderBy(r => r.IsEnabled ? 0 : 1),
        InstalledModSort.UpdatesFirst => rows.OrderBy(r => r.HasUpdate ? 0 : 1),
        _ => rows,
    };
}
