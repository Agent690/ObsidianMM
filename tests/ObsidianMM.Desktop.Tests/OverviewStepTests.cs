using CommunityToolkit.Mvvm.Input;
using ObsidianMM.Desktop.ViewModels;

namespace ObsidianMM.Desktop.Tests;

public class OverviewStepTests
{
    [Fact]
    public void A_step_button_names_its_action_and_the_item_for_screen_readers()
    {
        var step = new OverviewStep("Verify Black Myth: Wukong", "Required before any install is approved.", "Verify game", new RelayCommand(() => { }));

        Assert.Equal("Verify game: Verify Black Myth: Wukong", step.ActionName);
    }
}
