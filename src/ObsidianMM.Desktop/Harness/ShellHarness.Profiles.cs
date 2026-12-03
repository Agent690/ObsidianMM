using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Extensions.DependencyInjection;
using ObsidianMM.Core.Classification;
using ObsidianMM.Core.Downloads;
using ObsidianMM.Core.Installation;
using ObsidianMM.Core.Storage;
using ObsidianMM.Core.Updates;
using ObsidianMM.Desktop.Navigation;
using ObsidianMM.Desktop.ViewModels;
using ObsidianMM.Games;

namespace ObsidianMM.Desktop.Harness;

internal sealed partial class ShellHarness
{
    /// <summary>Profiles (Phase 16) on the fixture game: a copy, a test profile, Last Known Good, a relationship, switching there and back.</summary>
    private void ProfilesScreens(string directory, List<string> written)
    {
        // Profiles (Phase 16) on the fixture game: a copy, a test profile, Last Known Good and one relationship.
        if (Shell.Profiles is { } profiles)
        {
            Shell.NavigateTo(PageKey.Profiles);
            profiles.NewName = "Light";
            profiles.CreateCommand.Execute(null);
            profiles.NewName = "Try new mods";
            profiles.CreateTestCommand.Execute(null);
            profiles.MarkGoodCommand.Execute(null);
            profiles.RelationFrom = profiles.ModChoices.First(c => c.Name.StartsWith("Cloak", StringComparison.Ordinal));
            profiles.RelationTo = profiles.ModChoices.First(c => c.Name.StartsWith("UE4SS", StringComparison.Ordinal));
            profiles.AddRelationCommand.Execute(null);
            if (profiles.Profiles.Count != 3 || profiles.Relations.Count != 1)
            {
                throw new InvalidOperationException("Profiles were not created: " + profiles.StatusText);
            }

            Resize(1280, 1300);
            written.Add(Save(directory, "profiles-1-page.png", 1.0));
            Resize(1000, 1000);
            written.Add(Save(directory, "profiles-4-page-narrow.png", 1.0));
            Resize(1280, 1300);
            // U02: the Profile drop-down in the top bar lists the same profiles; nothing is switched here.
            Shell.OpenProfileSwitcherCommand.Execute(null);
            Flush();
            written.Add(Save(directory, "shell-profile-switcher.png", 1.0));
            Shell.CloseDropDownsCommand.Execute(null);
            Flush();

            // Switch to the test profile (a preview on My Mods), then disable a mod there.
            var previous = profiles.ActiveProfileName;
            var target = profiles.Profiles[2].Name;
            Await(() => profiles.Profiles[2].SwitchCommand.ExecuteAsync(null));
            if (Shell.CurrentPage.Key != PageKey.MyMods || profiles.ActiveProfileName != previous
                || Shell.MyMods.Installed.PendingConfirmation is not { CanConfirm: true } switchConfirmation
                || !switchConfirmation.Changes.Contains(target, StringComparison.Ordinal))
            {
                throw new InvalidOperationException("The switch should preview the target profile while the previous profile is still active.");
            }
            if (!Shell.MyMods.Installed.CanApplyPending)
            {
                throw new InvalidOperationException("Switching to the test profile was blocked: " + string.Join(" | ", Shell.MyMods.Installed.PendingBlockers));
            }

            Await(() => Shell.MyMods.Installed.ApplyPendingCommand.ExecuteAsync(null));
            Await(() => Shell.MyMods.Installed.InstalledMods.First(r => r.Name.StartsWith("Cloak", StringComparison.Ordinal)).ToggleCommand.ExecuteAsync(null));
            Await(() => Shell.MyMods.Installed.ApplyPendingCommand.ExecuteAsync(null));
            Shell.NavigateTo(PageKey.Profiles);
            if (!profiles.InTestProfile)
            {
                throw new InvalidOperationException("The test profile did not become active.");
            }

            written.Add(Save(directory, "profiles-2-in-test-profile.png", 1.0));

            // Go back: the preview re-enables the mod that was disabled in the test profile.
            Await(() => profiles.ReturnCommand.ExecuteAsync(null));
            written.Add(Save(directory, "profiles-3-switch-back-preview.png", 1.0));
            Await(() => Shell.MyMods.Installed.ApplyPendingCommand.ExecuteAsync(null));
            if (!Shell.MyMods.Installed.InstalledMods.First(r => r.Name.StartsWith("Cloak", StringComparison.Ordinal)).IsEnabled)
            {
                throw new InvalidOperationException("Going back to the previous profile did not re-enable the mod.");
            }
        }
    }
}
