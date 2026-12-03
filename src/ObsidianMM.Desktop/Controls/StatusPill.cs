using System.Windows;
using System.Windows.Controls;

namespace ObsidianMM.Desktop.Controls;

/// <summary>What a status pill reports. Each kind has its own icon as well as its colour, so colour is never the only cue.</summary>
public enum StatusKind
{
    /// <summary>Not checked yet, or nothing to report. Never shown as a success.</summary>
    Neutral,

    /// <summary>Checked and fine (Verified).</summary>
    Success,

    /// <summary>Needs attention (Update available).</summary>
    Warning,

    /// <summary>Something is wrong (Conflict).</summary>
    Error,
}

/// <summary>A small status label: icon + text + colour (Verified, Update, Conflict, Not checked yet).</summary>
public class StatusPill : Control
{
    public static readonly DependencyProperty KindProperty = DependencyProperty.Register(
        nameof(Kind), typeof(StatusKind), typeof(StatusPill), new PropertyMetadata(StatusKind.Neutral));

    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(
        nameof(Text), typeof(string), typeof(StatusPill), new PropertyMetadata(string.Empty));

    static StatusPill()
    {
        FocusableProperty.OverrideMetadata(typeof(StatusPill), new FrameworkPropertyMetadata(false));
    }

    public StatusKind Kind
    {
        get => (StatusKind)GetValue(KindProperty);
        set => SetValue(KindProperty, value);
    }

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }
}
