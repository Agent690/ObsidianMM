using System.Globalization;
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
    NeedsReview,
    Pinned,
}

/// <summary>One filter chip above the installed list: its name, how many mods it holds, and whether it is chosen.</summary>
public sealed class InstalledModFilterOption : ObservableObject
{
    private int _count;
    private bool _isSelected;

    public InstalledModFilterOption(InstalledModFilter filter, string label, IRelayCommand select)
    {
        Filter = filter;
        Label = label;
        SelectCommand = select;
    }

    public InstalledModFilter Filter { get; }

    public string Label { get; }

    public int Count
    {
        get => _count;
        set
        {
            if (SetProperty(ref _count, value))
            {
                OnPropertyChanged(nameof(CountText));
                OnPropertyChanged(nameof(AccessibleName));
            }
        }
    }

    public string CountText => Count.ToString("N0", CultureInfo.CurrentCulture);

    /// <summary>What a screen reader says for the chip, for example "Disabled, 2 mods".</summary>
    public string AccessibleName => string.Create(CultureInfo.CurrentCulture, $"{Label}, {Count:N0} mod(s)");

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    public IRelayCommand SelectCommand { get; }
}

/// <summary>What each filter keeps, and how the list summary names it.</summary>
public static class InstalledModFilters
{
    public static bool Keeps(this InstalledModFilter filter, InstalledModRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return filter switch
        {
            InstalledModFilter.Enabled => row.IsEnabled,
            InstalledModFilter.Disabled => !row.IsEnabled,
            InstalledModFilter.Updates => row.HasUpdate,
            InstalledModFilter.Pinned => row.Mod.Pinned,
            InstalledModFilter.NeedsReview => row.NeedsReview,
            _ => true,
        };
    }

    public static string Label(this InstalledModFilter filter) => filter switch
    {
        InstalledModFilter.Enabled => "Enabled",
        InstalledModFilter.Disabled => "Disabled",
        InstalledModFilter.Updates => "Updates",
        InstalledModFilter.NeedsReview => "Needs review",
        InstalledModFilter.Pinned => "Pinned",
        _ => "All",
    };

    /// <summary>Ends "Showing 2 of 5 installed mods: …".</summary>
    public static string Describe(this InstalledModFilter filter) => filter switch
    {
        InstalledModFilter.Enabled => "enabled",
        InstalledModFilter.Disabled => "disabled",
        InstalledModFilter.Updates => "with an update",
        InstalledModFilter.NeedsReview => "that need review",
        InstalledModFilter.Pinned => "pinned",
        _ => "all",
    };

    public static string NoneText(this InstalledModFilter filter) => filter switch
    {
        InstalledModFilter.Enabled => "No installed mod is enabled.",
        InstalledModFilter.Disabled => "No installed mod is disabled.",
        InstalledModFilter.Updates => "No installed mod has an update.",
        InstalledModFilter.NeedsReview => "No installed mod needs review.",
        InstalledModFilter.Pinned => "No installed mod is pinned.",
        _ => "No mods installed in this game yet.",
    };
}
