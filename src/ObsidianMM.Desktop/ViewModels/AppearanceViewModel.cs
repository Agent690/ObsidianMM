using System.Collections.ObjectModel;
using System.Data.Common;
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

public enum SettingsSection
{
    Appearance,
    Safety,
}

/// <summary>
/// Settings → Appearance: theme, interface size, glow and reduced effects. Changes preview live; Apply saves, Cancel reverts to the saved choice,
/// Reset previews the defaults without saving.
/// </summary>
public sealed class AppearanceViewModel : ObservableObject
{
    private readonly IAppearanceSettingsStore _store;
    private readonly IThemeApplier _applier;
    private readonly IGameThemeStore? _gameThemes;
    private AppearanceSettings _saved;
    private ThemeOptionViewModel _selectedTheme;
    private int _glowIntensity;
    private bool _reducedEffects;
    private int _uiScale = AppearanceSettings.DefaultUiScale;
    private bool _compact;
    private AppearanceDetail _displayDetail;
    private SettingsSection _selectedSettingsSection;
    private string _statusMessage = string.Empty;
    private bool _suppressPreview;
    private string? _gameId;
    private string? _gameName;
    private string? _savedGameTheme;
    private bool _gameThemeReadFailed;
    private bool _useThemeForGameOnly;

    public AppearanceViewModel(IAppearanceSettingsStore store, IThemeApplier applier, IGameThemeStore? gameThemes = null)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(applier);
        _store = store;
        _applier = applier;
        _gameThemes = gameThemes;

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

    public IReadOnlyList<AppearanceDetail> DisplayDetailOptions { get; } = Enum.GetValues<AppearanceDetail>();

    public AppearanceDetail DisplayDetail
    {
        get => _displayDetail;
        set
        {
            if (Enum.IsDefined(value) && SetProperty(ref _displayDetail, value))
            {
                OnPropertyChanged(nameof(ShowGlowAdjustment));
                OnPropertyChanged(nameof(ShowThemeContrast));
                Preview(applyTheme: false);
            }
        }
    }

    public bool ShowGlowAdjustment => DisplayDetail is AppearanceDetail.Advanced or AppearanceDetail.Expert;

    public bool ShowThemeContrast => DisplayDetail == AppearanceDetail.Expert;

    public SettingsSection SelectedSettingsSection
    {
        get => _selectedSettingsSection;
        set
        {
            if (SetProperty(ref _selectedSettingsSection, value))
            {
                OnPropertyChanged(nameof(ShowSafetySection));
            }
        }
    }

    public bool ShowSafetySection => SelectedSettingsSection == SettingsSection.Safety;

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

    /// <summary>True while a game is in use and a theme can be kept for it alone.</summary>
    public bool HasGame => _gameThemes is not null && _gameId is not null && !_gameThemeReadFailed;

    public string GameThemeText => $"Use this theme only for {_gameName}";

    /// <summary>
    /// Keep the selected theme for the game in use only; other games keep the shared theme. Turning it off previews the
    /// shared theme. Saved by Apply, like everything else here.
    /// </summary>
    public bool UseThemeForGameOnly
    {
        get => _useThemeForGameOnly;
        set
        {
            if (!SetProperty(ref _useThemeForGameOnly, value))
            {
                return;
            }

            if (!value)
            {
                SelectedTheme = Themes.FirstOrDefault(t => t.Id == _saved.ThemeId) ?? Themes[0];
            }

            Preview();
        }
    }

    /// <summary>
    /// Shows the appearance for the game now in use: its own theme if one was kept for it, otherwise the shared theme. A
    /// preview that was not applied is discarded. Does nothing without a game theme store.
    /// </summary>
    public void UseGame(string? gameId, string? gameName)
    {
        if (_gameThemes is null || (gameId == _gameId && gameName == _gameName))
        {
            return;
        }

        var wasDirty = IsDirty;
        _gameId = gameId;
        _gameName = gameName;
        _savedGameTheme = null;
        _gameThemeReadFailed = false;
        try
        {
            if (gameId is not null)
            {
                _savedGameTheme = ThemeCatalog.Find(_gameThemes.Load(gameId))?.Id;
            }
        }
        catch (Exception ex) when (IsStoreFailure(ex))
        {
            // A failed read leaves the saved override unknown. Keep it untouched until the game can be read again.
            _gameThemeReadFailed = true;
        }

        LoadInto(SavedForGame);
        _applier.Apply(SavedForGame);
        var message = wasDirty ? "Unsaved appearance changes were discarded because the game changed." : string.Empty;
        StatusMessage = _gameThemeReadFailed
            ? $"Could not read the theme for {gameName}. The shared theme is in use. {message}".TrimEnd()
            : message;
        OnPropertyChanged(nameof(HasGame));
        OnPropertyChanged(nameof(GameThemeText));
        RaiseDirtyChanged();
    }

    public string UiScaleText => string.Create(CultureInfo.InvariantCulture, $"{UiScale}%");

    public AppearanceSettings PreviewSettings => new(SelectedTheme.Id, GlowIntensity, ReducedEffects, UiScale, Compact, DisplayDetail);

    public AppearanceSettings SavedSettings => _saved;

    /// <summary>What is saved for the game in use: the shared settings with the game's own theme, if it has one.</summary>
    private AppearanceSettings SavedForGame => _savedGameTheme is { } id ? _saved with { ThemeId = id } : _saved;

    public bool IsDirty => PreviewSettings != SavedForGame || (HasGame && UseThemeForGameOnly != (_savedGameTheme is not null));

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    public void Apply()
    {
        var next = PreviewSettings;
        var gameOnly = HasGame && UseThemeForGameOnly;

        // A theme kept for one game leaves the shared theme as it was; every other setting is shared.
        var shared = gameOnly ? next with { ThemeId = _saved.ThemeId } : next;
        var gameTheme = gameOnly ? next.ThemeId : null;
        var sharedSaved = false;
        try
        {
            if (shared != _saved)
            {
                _store.Save(shared);
                _saved = shared;
                sharedSaved = true;
            }

            if (HasGame && gameTheme != _savedGameTheme)
            {
                _gameThemes!.Save(_gameId!, gameTheme);
                _savedGameTheme = gameTheme;
            }
        }
        catch (Exception ex) when (IsStoreFailure(ex))
        {
            StatusMessage = sharedSaved
                ? $"Shared appearance saved. Could not save the theme for {_gameName}: {ex.Message}"
                : $"Could not save appearance settings: {ex.Message}";
            RaiseDirtyChanged();
            return;
        }

        StatusMessage = gameOnly
            ? $"Appearance saved. {SelectedTheme.Name} is used for {_gameName}; other games keep {ThemeName(_saved.ThemeId)}."
            : "Appearance saved.";
        RaiseDirtyChanged();
    }

    public void Cancel()
    {
        LoadInto(SavedForGame);
        _applier.Apply(SavedForGame);
        StatusMessage = "Changes discarded.";
        RaiseDirtyChanged();
    }

    /// <summary>Previews the editable defaults without changing a saved theme. Nothing is saved until Apply.</summary>
    public void ResetToDefaults()
    {
        LoadInto(AppearanceSettings.Default with { ThemeId = SavedForGame.ThemeId }, HasGame && _savedGameTheme is not null);
        _applier.Apply(PreviewSettings);
        StatusMessage = "Defaults previewed. Apply to keep them.";
        RaiseDirtyChanged();
    }

    private void Preview(bool applyTheme = true)
    {
        if (_suppressPreview)
        {
            return;
        }

        if (applyTheme)
        {
            _applier.Apply(PreviewSettings);
        }

        StatusMessage = IsDirty ? "Previewing. Apply to keep, Cancel to go back." : string.Empty;
        RaiseDirtyChanged();
    }

    private void LoadInto(AppearanceSettings settings, bool? useThemeForGameOnly = null)
    {
        _suppressPreview = true;
        try
        {
            SelectedTheme = Themes.FirstOrDefault(t => t.Id == settings.ThemeId) ?? Themes[0];
            GlowIntensity = settings.GlowIntensity;
            ReducedEffects = settings.ReducedEffects;
            UiScale = settings.UiScale;
            Compact = settings.Compact;
            DisplayDetail = settings.DisplayDetail;
            SetProperty(ref _useThemeForGameOnly, useThemeForGameOnly ?? (HasGame && _savedGameTheme is not null && settings == SavedForGame), nameof(UseThemeForGameOnly));
        }
        finally
        {
            _suppressPreview = false;
        }
    }

    private string ThemeName(string id) => Themes.FirstOrDefault(t => t.Id == id)?.Name ?? id;

    private static bool IsStoreFailure(Exception exception) =>
        exception is IOException or UnauthorizedAccessException or DbException;

    private void RaiseDirtyChanged()
    {
        OnPropertyChanged(nameof(IsDirty));
        ApplyCommand.NotifyCanExecuteChanged();
        CancelCommand.NotifyCanExecuteChanged();
    }
}
