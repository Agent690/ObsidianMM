using System.Windows.Input;
using ObsidianMM.Desktop.Controls;

namespace ObsidianMM.Desktop.Tests;

/// <summary>
/// Original Glass kit #06 (search field): a search box shows what it searches, clears with one click or Esc, and
/// names the keyboard shortcut that focuses it. WPF controls need a single-threaded apartment, so each case runs on one.
/// </summary>
public class SearchBoxTests
{
    private static void OnSta(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                failure = ex;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure is not null)
        {
            throw new InvalidOperationException("The STA test failed.", failure);
        }
    }

    [Fact]
    public void Clear_empties_the_search() => OnSta(() =>
    {
        var box = new SearchBox { Text = "Texture" };

        Assert.True(SearchBox.ClearCommand.CanExecute(null, box));
        SearchBox.ClearCommand.Execute(null, box);

        Assert.Equal(string.Empty, box.Text);
        Assert.False(SearchBox.ClearCommand.CanExecute(null, box));
    });

    [Fact]
    public void Escape_clears_a_search_but_leaves_an_empty_box_alone() => OnSta(() =>
    {
        var box = new SearchBox { Text = "Texture" };

        Assert.True(box.HandleEscape());
        Assert.Equal(string.Empty, box.Text);

        // An empty box lets Escape through, so the window can still close menus and dialogs.
        Assert.False(box.HandleEscape());
    });

    [Fact]
    public void The_shortcut_text_becomes_a_key_gesture() => OnSta(() =>
    {
        var box = new SearchBox { Shortcut = "Ctrl+F" };

        var gesture = Assert.IsType<KeyGesture>(box.ShortcutGesture());
        Assert.Equal(Key.F, gesture.Key);
        Assert.Equal(ModifierKeys.Control, gesture.Modifiers);
        Assert.Null(new SearchBox().ShortcutGesture());
    });
}
