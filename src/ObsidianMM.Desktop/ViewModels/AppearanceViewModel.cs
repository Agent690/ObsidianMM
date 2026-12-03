using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ObsidianMM.Core.Appearance;
using ObsidianMM.Desktop.Themes;

namespace ObsidianMM.Desktop.ViewModels;

public sealed class ThemeOptionViewModel
{
    public ThemeOptionViewModel(ThemePalette palette)
    {
        ArgumentNullException.ThrowIfNull(palette);
        Palette = palette;
        var tokens = palette.Derive();
        var textContrast = tokens.MinimumContrast(tokens.TextSecondary);
        ContrastText = string.Create(CultureInfo.InvariantCulture, $"Text contrast {textContrast:0.0}:1 (AA)");
    }

    public ThemePalette Palette { get; }

    public string Id => Palette.Id;

    public string Name => Palette.Name;

    public string Description => Palette.Description;

    public string CanvasHex => Palette.Canvas.ToHex();

    public string PanelHex => Palette.Panel.ToHex();

    public string AccentHex => Palette.Accent.ToHex();

    public string SecondaryAccentHex => Palette.SecondaryAccent.ToHex();

    public string ContrastText { get; }
}

/// <summary>
/// Settings → Appearance: theme, interface size, glow and reduced effects. Changes preview live; Apply saves, Cancel reverts to the saved choice,
/// Reset previews the defaults without saving.
/// </summary>
public sealed class AppearanceViewModel : ObservableObject
{
    private readonly IAppearanceSettingsStore _store;
    private readonly IThemeApplier _applier;
    private AppearanceSettings _saved;
    private ThemeOptionViewModel _selectedTheme;
    private int _glowIntensity;
    private bool _reducedEffects;
    private int _uiScale = AppearanceSettings.DefaultUiScale;
    private bool _compact;
    private string _statusMessage = string.Empty;
    private bool _suppressPreview;

    public AppearanceViewModel(IAppearanceSettingsStore store, IThemeApplier applier, IGameThemeStore? gameThemes = null)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(applier);
        _store = store;
        _applier = applier;

        Themes = new ObservableCollection<ThemeOptionViewModel>(ThemeCatalog.All.Select(p => new ThemeOptionViewModel(p)));

        ApplyCommand = new RelayCommand(Apply, () => IsDirty);
        CancelCommand = new RelayCommand(Cancel, () => IsDirty);
        ResetCommand = new RelayCommand(ResetToDefaults);

        _saved = _store.Load().Normalize();
        _selectedTheme = Themes[0];
        LoadInto(_saved);
        _applier.Apply(_saved);
    }

    public ObservableCollection<ThemeOptionViewModel> Themes { get; }

    public IRelayCommand ApplyCommand { get; }

    public IRelayCommand CancelCommand { get; }

    public IRelayCommand ResetCommand { get; }

    public int MinGlow => AppearanceSettings.MinGlow;

    public int MaxGlow => AppearanceSettings.MaxGlow;

    public ThemeOptionViewModel SelectedTheme
    {
        get => _selectedTheme;
        set
        {
            if (value is not null && SetProperty(ref _selectedTheme, value))
            {
                Preview();
            }
        }
    }

    public int GlowIntensity
    {
        get => _glowIntensity;
        set
        {
            if (SetProperty(ref _glowIntensity, Math.Clamp(value, AppearanceSettings.MinGlow, AppearanceSettings.MaxGlow)))
            {
                OnPropertyChanged(nameof(GlowText));
                Preview();
            }
        }
    }

    public string GlowText => string.Create(CultureInfo.InvariantCulture, $"{GlowIntensity}%");

    public bool ReducedEffects
    {
        get => _reducedEffects;
        set
        {
            if (SetProperty(ref _reducedEffects, value))
            {
                OnPropertyChanged(nameof(IsGlowAdjustable));
                Preview();
            }
        }
    }

    public bool IsGlowAdjustable => !ReducedEffects;

    public int MinUiScale => AppearanceSettings.MinUiScale;

    public int MaxUiScale => AppearanceSettings.MaxUiScale;

    /// <summary>Size of the whole interface in percent. Previews live, like the other settings.</summary>
    public int UiScale
    {
        get => _uiScale;
        set
        {
            if (SetProperty(ref _uiScale, AppearanceSettings.NormalizeUiScale(value)))
            {
                OnPropertyChanged(nameof(UiScaleText));
                Preview();
            }
        }
    }

    /// <summary>Compact spacing: panels, buttons and list rows sit closer together. Previews live.</summary>
    public bool Compact
    {
        get => _compact;
        set
        {
            if (SetProperty(ref _compact, value))
            {
                Preview();
            }
        }
    }

    // Per-game theme: placeholders until the implementation (tests first).
    public bool HasGame => false;

    public string GameThemeText => string.Empty;

    public bool UseThemeForGameOnly { get; set; }

    public void UseGame(string? gameId, string? gameName)
    {
    }

    public string UiScaleText => string.Create(CultureInfo.InvariantCulture, $"{UiScale}%");

    public AppearanceSettings PreviewSettings => new(SelectedTheme.Id, GlowIntensity, ReducedEffects, UiScale, Compact);

    public AppearanceSettings SavedSettings => _saved;

    public bool IsDirty => PreviewSettings != _saved;

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    public void Apply()
    {
        var next = PreviewSettings;
        try
        {
            _store.Save(next);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            StatusMessage = $"Could not save appearance settings: {ex.Message}";
            return;
        }

        _saved = next;
        StatusMessage = "Appearance saved.";
        RaiseDirtyChanged();
    }

    public void Cancel()
    {
        LoadInto(_saved);
        _applier.Apply(_saved);
        StatusMessage = "Changes discarded.";
        RaiseDirtyChanged();
    }

    /// <summary>Previews the defaults. Nothing is saved until Apply.</summary>
    public void ResetToDefaults()
    {
        LoadInto(AppearanceSettings.Default);
        _applier.Apply(PreviewSettings);
        StatusMessage = "Defaults previewed. Apply to keep them.";
        RaiseDirtyChanged();
    }

    private void Preview()
    {
        if (_suppressPreview)
        {
            return;
        }

        _applier.Apply(PreviewSettings);
        StatusMessage = IsDirty ? "Previewing. Apply to keep, Cancel to go back." : string.Empty;
        RaiseDirtyChanged();
    }

    private void LoadInto(AppearanceSettings settings)
    {
        _suppressPreview = true;
        try
        {
            SelectedTheme = Themes.FirstOrDefault(t => t.Id == settings.ThemeId) ?? Themes[0];
            GlowIntensity = settings.GlowIntensity;
            ReducedEffects = settings.ReducedEffects;
            UiScale = settings.UiScale;
            Compact = settings.Compact;
        }
        finally
        {
            _suppressPreview = false;
        }
    }

    private void RaiseDirtyChanged()
    {
        OnPropertyChanged(nameof(IsDirty));
        ApplyCommand.NotifyCanExecuteChanged();
        CancelCommand.NotifyCanExecuteChanged();
    }
}
