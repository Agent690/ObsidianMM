using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ObsidianMM.Desktop.ViewModels;

/// <summary>Which installed mods the My Mods list shows, together with the search.</summary>
public enum InstalledModFilter
{
    All,
    Enabled,
    Disabled,
    Updates,
    Pinned,
}

/// <summary>Placeholder until the filters are built.</summary>
public sealed class InstalledModFilterOption : ObservableObject
{
    public InstalledModFilterOption(InstalledModFilter filter, string label, IRelayCommand select)
    {
        Filter = filter;
        Label = label;
        SelectCommand = select;
    }

    public InstalledModFilter Filter { get; }

    public string Label { get; }

    public int Count { get; set; }

    public bool IsSelected { get; set; }

    public IRelayCommand SelectCommand { get; }
}
