using System.Windows;
using System.Windows.Controls;

namespace ObsidianMM.Desktop.Controls;

/// <summary>A banner's kind: sets its icon and colour.</summary>
public enum BannerKind
{
    Info,
    Success,
    Warning,
    Error,
}

/// <summary>
/// A message across the page. Errors say what happened (<see cref="Cause"/>), what it means (<see cref="Consequence"/>)
/// and what to do (<see cref="Fix"/>); a line that is empty is not shown.
/// </summary>
public class Banner : Control
{
    public static readonly DependencyProperty KindProperty = DependencyProperty.Register(
        nameof(Kind), typeof(BannerKind), typeof(Banner), new PropertyMetadata(BannerKind.Info));

    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(
        nameof(Title), typeof(string), typeof(Banner), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty CauseProperty = DependencyProperty.Register(
        nameof(Cause), typeof(string), typeof(Banner), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty ConsequenceProperty = DependencyProperty.Register(
        nameof(Consequence), typeof(string), typeof(Banner), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty FixProperty = DependencyProperty.Register(
        nameof(Fix), typeof(string), typeof(Banner), new PropertyMetadata(string.Empty));

    static Banner()
    {
        FocusableProperty.OverrideMetadata(typeof(Banner), new FrameworkPropertyMetadata(false));
    }

    public BannerKind Kind
    {
        get => (BannerKind)GetValue(KindProperty);
        set => SetValue(KindProperty, value);
    }

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    /// <summary>What happened.</summary>
    public string Cause
    {
        get => (string)GetValue(CauseProperty);
        set => SetValue(CauseProperty, value);
    }

    /// <summary>What it means for the user.</summary>
    public string Consequence
    {
        get => (string)GetValue(ConsequenceProperty);
        set => SetValue(ConsequenceProperty, value);
    }

    /// <summary>The next thing to do.</summary>
    public string Fix
    {
        get => (string)GetValue(FixProperty);
        set => SetValue(FixProperty, value);
    }
}
