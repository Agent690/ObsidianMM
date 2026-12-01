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
    /// <summary>Frameworks (Phase 15) on the verified fixture game: folder checked, consent required, framework installed.</summary>
    private void FrameworksScreens(string directory, List<string> written, ArchiveFixtures archives)
    {
        // Frameworks (Phase 15) on the verified fixture game: the check covered the framework folder, a framework
        // install needs a separate consent, and the installed framework shows on the Frameworks page.
        Shell.NavigateTo(PageKey.Frameworks);
        if (Shell.Frameworks is not { FrameworksAllowed: true } frameworks)
        {
            throw new InvalidOperationException("The framework folder check did not allow frameworks on the fixture game: " + Shell.Frameworks?.FolderCheckText);
        }

        written.Add(Save(directory, "frameworks-1-folder-checked.png", 1.0));
        Shell.NavigateTo(PageKey.MyMods);
        Await(() => Shell.MyMods.Check.CheckAsync(archives.Ue4ss));
        Await(Shell.MyMods.Install.PreviewInstallAsync);
        if (!Shell.MyMods.Install.CodeConsentRequired || Shell.MyMods.Install.InstallCommand.CanExecute(null))
        {
            throw new InvalidOperationException("A framework install did not require consent: " + Shell.MyMods.Install.DecisionText + " " + string.Join(" | ", Shell.MyMods.Install.Blockers));
        }

        Resize(1280, 2700); // Tall enough to show the consent box and the disabled Install button under the report.
        written.Add(Save(directory, "frameworks-2-consent-required.png", 1.0));
        Shell.MyMods.Install.CodeConsent = true;
        Await(() => Shell.MyMods.Install.InstallCommand.ExecuteAsync(null));
        Shell.NavigateTo(PageKey.Frameworks);
        if (!frameworks.Frameworks[0].IsInstalled)
        {
            throw new InvalidOperationException("The fixture framework did not install: " + Shell.MyMods.Install.InstallResultText + " " + Shell.MyMods.Install.DecisionText);
        }

        Resize(1280, 900);
        written.Add(Save(directory, "frameworks-3-ue4ss-installed.png", 1.0));
        Shell.NavigateTo(PageKey.MyMods);
    }
}
