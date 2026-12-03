using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ObsidianMM.Desktop.ViewModels;

/// <summary>Placeholder until sorting is built.</summary>
public enum InstalledModSort
{
    LoadOrder,
    Name,
    EnabledFirst,
    UpdatesFirst,
}

/// <summary>Placeholder until sorting is built.</summary>
public sealed class InstalledModSortOption : ObservableObject
{
    public InstalledModSortOption(InstalledModSort sort, string label, IRelayCommand select)
    {
        Sort = sort;
        Label = label;
        SelectCommand = select;
    }

    public InstalledModSort Sort { get; }

    public string Label { get; }

    public bool IsSelected { get; set; }

    public IRelayCommand SelectCommand { get; }
}
