using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace ObsidianMM.Desktop.Controls;

/// <summary>Displays the pending decision and commands supplied by the page.</summary>
public sealed class ConfirmButton : Control
{
    public static readonly DependencyProperty PromptProperty = DependencyProperty.Register(
        nameof(Prompt), typeof(string), typeof(ConfirmButton), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty ConfirmTextProperty = DependencyProperty.Register(
        nameof(ConfirmText), typeof(string), typeof(ConfirmButton), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty ConfirmCommandProperty = DependencyProperty.Register(
        nameof(ConfirmCommand), typeof(ICommand), typeof(ConfirmButton));

    public static readonly DependencyProperty KeepCommandProperty = DependencyProperty.Register(
        nameof(KeepCommand), typeof(ICommand), typeof(ConfirmButton));

    static ConfirmButton()
    {
        FocusableProperty.OverrideMetadata(typeof(ConfirmButton), new FrameworkPropertyMetadata(false));
    }

    public string Prompt
    {
        get => (string)GetValue(PromptProperty);
        set => SetValue(PromptProperty, value);
    }

    public string ConfirmText
    {
        get => (string)GetValue(ConfirmTextProperty);
        set => SetValue(ConfirmTextProperty, value);
    }

    public ICommand? ConfirmCommand
    {
        get => (ICommand?)GetValue(ConfirmCommandProperty);
        set => SetValue(ConfirmCommandProperty, value);
    }

    public ICommand? KeepCommand
    {
        get => (ICommand?)GetValue(KeepCommandProperty);
        set => SetValue(KeepCommandProperty, value);
    }
}
