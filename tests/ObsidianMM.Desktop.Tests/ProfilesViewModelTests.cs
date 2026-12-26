using System.IO;
using ObsidianMM.Application.Mods;
using ObsidianMM.Core.Classification;
using ObsidianMM.Core.Games;
using ObsidianMM.Core.Installation;
using ObsidianMM.Core.Lifecycle;
using ObsidianMM.Core.Profiles;
using ObsidianMM.Core.Storage;
using ObsidianMM.Deployment;
using ObsidianMM.Desktop.Navigation;
using ObsidianMM.Desktop.ViewModels;
using ObsidianMM.Games;
using ObsidianMM.Games.Classification;

namespace ObsidianMM.Desktop.Tests;

public sealed class ProfilesViewModelTests : IDisposable
{
    private static readonly KnownInstallation Game = new(5, GameProfiles.BlackMythWukong.AdapterId, @"C:\Games\Fixture", DetectionSource.Manual, "b1");
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "ObsidianMM.ProfilesVm." + Guid.NewGuid().ToString("N"));

    public ProfilesViewModelTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private sealed record Setup(ProfilesViewModel Vm, FakeProfiles Profiles, FakeRelations Relations, FakeTransfer Transfer, LifecycleFlowTests.FakeLifecycle Lifecycle, MyModsViewModel MyMods);

    private Setup Create(string? openFile = null, string? saveFile = null)
    {
        var active = new TestActiveGame(Game);
        var installed = new[] { new InstalledMod(1, 1, "Alpha", new string('a', 64), "Alpha.zip", true, 1), new InstalledMod(2, 2, "Beta", new string('b', 64), "Beta.zip", true, 1) };
        var lifecycle = new LifecycleFlowTests.FakeLifecycle(installed);
        var myMods = new MyModsViewModel(new FakeStager(), new FakeFilePicker(), new ArchiveClassificationQuery(new UnrealPackageClassifier(), GameProfiles.All), active, null, null, null, lifecycle);
        var profiles = new FakeProfiles();
        var relations = new FakeRelations();
        var transfer = new FakeTransfer();
        var vm = new ProfilesViewModel(active, profiles, relations, transfer, lifecycle, new FakeMods(installed), myMods,
            new FakeFilePicker(openFile), new FakeSavePicker(saveFile));
        return new Setup(vm, profiles, relations, transfer, lifecycle, myMods);
    }

    [Fact]
    public void Lists_profiles_and_the_active_one_cannot_be_switched_to_or_deleted()
    {
        var s = Create();

        var row = Assert.Single(s.Vm.Profiles);
        Assert.Equal("Default", row.Name);
        Assert.Contains("Active", row.Details, StringComparison.Ordinal);
        Assert.False(row.SwitchCommand.CanExecute(null));
        Assert.False(row.DeleteCommand.CanExecute(null));
        Assert.Equal(new[] { "Alpha", "Beta" }, s.Vm.ModChoices.Select(c => c.Name));
    }

    [Fact]
    public void The_profiles_heading_counts_the_profiles()
    {
        // Original Glass look: headings carry the real count.
        var s = Create();
        Assert.Equal("Profiles · 1", s.Vm.ProfilesTitle);

        s.Vm.NewName = "Light";
        s.Vm.CreateCommand.Execute(null);

        Assert.Equal("Profiles · 2", s.Vm.ProfilesTitle);
    }

    [Fact]
    public void Delete_requires_confirmation_and_keeps_profile_on_cancel()
    {
        var s = Create();
        s.Vm.NewName = "Light";
        s.Vm.CreateCommand.Execute(null);
        var row = s.Vm.Profiles[1];

        row.DeleteCommand.Execute(null);

        Assert.Contains(s.Profiles.List(Game.Id), profile => profile.Id == row.Profile.Id);
        s.Vm.CancelDeleteCommand.Execute(null);
        Assert.Contains(s.Profiles.List(Game.Id), profile => profile.Id == row.Profile.Id);

        row.DeleteCommand.Execute(null);
        Assert.True(s.Vm.ConfirmDeleteCommand.CanExecute(null));
        s.Vm.ConfirmDeleteCommand.Execute(null);
        Assert.DoesNotContain(s.Profiles.List(Game.Id), profile => profile.Id == row.Profile.Id);
        Assert.Null(s.Lifecycle.SwitchedToProfile);
    }

    [Fact]
    public void New_profiles_copy_the_current_setup_and_change_nothing_in_the_game()
    {
        var s = Create();
        s.Vm.NewName = "Light";

        s.Vm.CreateCommand.Execute(null);
        s.Vm.CreateTestCommand.Execute(null);

        Assert.Equal(new[] { "Default", "Light", "Test" }, s.Vm.Profiles.Select(p => p.Name));
        Assert.True(s.Vm.Profiles[2].IsTest);
        Assert.Contains("Nothing in the game changed", s.Vm.StatusText, StringComparison.Ordinal);
        Assert.Null(s.Lifecycle.SwitchedToProfile);
    }

    [Fact]
    public async Task Switching_prepares_a_preview_on_my_mods()
    {
        var s = Create();
        s.Vm.NewName = "Light";
        s.Vm.CreateCommand.Execute(null);
        var shown = false;
        s.Vm.ShowMyMods += (_, _) => shown = true;

        await s.Vm.Profiles[1].SwitchCommand.ExecuteAsync(null);

        Assert.Equal(s.Vm.Profiles[1].Profile.Id, s.Lifecycle.SwitchedToProfile);
        Assert.True(shown);
        Assert.Equal("Switch profile", s.MyMods.Installed.PendingTitle);
    }

    [Fact]
    public void In_a_test_profile_the_page_offers_the_way_back()
    {
        var s = Create();
        s.Vm.NewName = "Try";
        s.Vm.CreateTestCommand.Execute(null);
        s.Profiles.Activate(2, returnTo: 1);

        s.Vm.Refresh();

        Assert.True(s.Vm.InTestProfile);
        Assert.Contains("\"Default\"", s.Vm.ReturnText, StringComparison.Ordinal);
        Assert.True(s.Vm.ReturnCommand.CanExecute(null));
    }

    [Fact]
    public void Relationships_are_added_and_refusals_are_explained()
    {
        var s = Create();
        s.Vm.RelationFrom = s.Vm.ModChoices[0];
        s.Vm.RelationTo = s.Vm.ModChoices[1];

        s.Vm.AddRelationCommand.Execute(null);
        Assert.Equal("Alpha needs Beta", Assert.Single(s.Vm.Relations).Text);

        s.Relations.Refuse = "This would make a cycle of requirements.";
        s.Vm.RelationFrom = s.Vm.ModChoices[1];
        s.Vm.RelationTo = s.Vm.ModChoices[0];
        s.Vm.AddRelationCommand.Execute(null);
        Assert.Equal("This would make a cycle of requirements.", s.Vm.StatusText);

        s.Vm.Relations[0].RemoveCommand.Execute(null);
        Assert.Empty(s.Vm.Relations);
    }

    [Fact]
    public void Last_known_good_is_marked_from_the_live_setup()
    {
        var s = Create();
        Assert.StartsWith("No Last Known Good", s.Vm.LastKnownGoodText, StringComparison.Ordinal);

        s.Vm.MarkGoodCommand.Execute(null);

        Assert.StartsWith("Last Known Good: \"Default\"", s.Vm.LastKnownGoodText, StringComparison.Ordinal);
    }

    [Fact]
    public void Export_writes_the_file_and_import_lists_what_is_missing()
    {
        var target = Path.Combine(_dir, "out.json");
        var source = Path.Combine(_dir, "in.json");
        File.WriteAllText(source, "{}");
        var s = Create(openFile: source, saveFile: target);

        s.Vm.Profiles[0].ExportCommand.Execute(null);
        Assert.Equal("exported", File.ReadAllText(target));

        s.Vm.ImportCommand.Execute(null);
        Assert.Contains("1 missing", s.Vm.StatusText, StringComparison.Ordinal);
        Assert.Contains(s.Vm.ImportLines, l => l.Contains("nexusmods.com", StringComparison.Ordinal));
        Assert.Single(s.Vm.Profiles); // The fake import does not add a profile; the real one is covered by ProfileTests.
    }

    [Fact]
    public void A_bad_import_file_is_reported_and_creates_nothing()
    {
        var source = Path.Combine(_dir, "bad.json");
        File.WriteAllText(source, "{}");
        var s = Create(openFile: source);
        s.Transfer.Refuse = true;

        s.Vm.ImportCommand.Execute(null);

        Assert.StartsWith("Not imported:", s.Vm.StatusText, StringComparison.Ordinal);
        Assert.Single(s.Vm.Profiles);
    }

    [Fact]
    public void The_shell_shows_the_profiles_page()
    {
        var s = Create();
        var shell = new ShellViewModel(new TaskCenterViewModel(), new AppearanceViewModel(new FakeSettingsStore(), new FakeThemeApplier()),
            TestShell.CreateGames(), s.MyMods, null, null, null, s.Vm);

        shell.NavigateTo(PageKey.Profiles);

        Assert.Same(s.Vm, shell.CurrentPage.Body);
        Assert.Equal("Profile: Default", shell.ProfileText);

        s.Vm.NewName = "Try";
        s.Vm.CreateTestCommand.Execute(null);
        s.Profiles.Activate(2, returnTo: 1);
        s.Vm.Refresh();
        Assert.Equal("Profile: Try (test)", shell.ProfileText);
    }

    // ───────────────────────────── Fakes ─────────────────────────────

    internal sealed class FakeSavePicker(string? result) : ISaveFilePicker
    {
        public string? PickSaveFile(string title, string filter, string suggestedName) => result;
    }

    internal sealed class FakeProfiles : IProfileStore
    {
        private readonly List<ModProfile> _profiles = [new(1, 5, "Default", false, true, null, 2, 2)];
        private RestorePoint? _good;

        public void Activate(long id, long? returnTo)
        {
            for (var i = 0; i < _profiles.Count; i++)
            {
                _profiles[i] = _profiles[i] with { IsActive = _profiles[i].Id == id, ReturnProfileId = _profiles[i].Id == id ? returnTo : null };
            }
        }

        public IReadOnlyList<ModProfile> List(long installationId) => [.. _profiles];

        public ModProfile GetActive(long installationId) => _profiles.Single(p => p.IsActive);

        public ModProfile Create(long installationId, string name, bool isTest, bool copyActive)
        {
            var profile = new ModProfile(_profiles.Count + 1, installationId, name, isTest, false, null, 2, 2);
            _profiles.Add(profile);
            return profile;
        }

        public void Rename(long profileId, string name) => throw new NotSupportedException();

        public void Delete(long profileId) => _profiles.RemoveAll(p => p.Id == profileId);

        public IReadOnlyDictionary<long, bool> GetStates(long profileId) => new Dictionary<long, bool> { [1] = true, [2] = true };

        public void SetWanted(long profileId, long modVersionId, bool enabled)
        {
        }

        public void CompleteSwitch(long installationId, long fromProfileId, long toProfileId, IReadOnlyDictionary<long, bool> fromWanted,
            IReadOnlyDictionary<long, bool> actual, long? returnProfileId) => throw new NotSupportedException();

        public RestorePoint MarkLastKnownGood(long installationId, string label) =>
            _good = new RestorePoint(1, installationId, label, DateTimeOffset.UtcNow, label,
                [new RestorePointMod(1, "Alpha", true, new string('a', 64)), new RestorePointMod(2, "Beta", true, new string('b', 64))]);

        public RestorePoint? GetLastKnownGood(long installationId) => _good;
    }

    internal sealed class FakeRelations : IModRelationStore
    {
        private readonly List<ModRelation> _relations = [];

        public string? Refuse { get; set; }

        public IReadOnlyList<ModRelation> List(long installationId) => [.. _relations];

        public void Add(long installationId, long modId, long otherModId, ModRelationKind kind)
        {
            if (Refuse is not null)
            {
                throw new InvalidOperationException(Refuse);
            }

            _relations.Add(new ModRelation(modId, otherModId, kind));
        }

        public void Remove(long installationId, long modId, long otherModId, ModRelationKind kind) =>
            _relations.RemoveAll(r => r.ModId == modId && r.OtherModId == otherModId && r.Kind == kind);
    }

    internal sealed class FakeTransfer : IProfileTransfer
    {
        public bool Refuse { get; set; }

        public string Export(long installationId, string adapterId, long profileId) => "exported";

        public ProfileImportResult Import(long installationId, string adapterId, string json)
        {
            if (Refuse)
            {
                throw new ProfileManifestException("This is not an ObsidianMM profile file.");
            }

            return new ProfileImportResult(new ModProfile(9, installationId, "Shared (imported)", false, false, null, 1, 2), 1,
                [new MissingMod("Gamma", "2.0", new Uri("https://www.nexusmods.com/blackmythwukong/mods/3?tab=files"))], []);
        }
    }

    internal sealed class FakeMods(InstalledMod[] installed) : IModRepository
    {
        public IReadOnlyList<InstalledMod> ListInstalled(long installationId) => installed;

        public IReadOnlyList<ModFileRecord> GetFiles(long modVersionId) => [];

        public RegisteredVersion RegisterPending(long installationId, string modName, StoredArchive archive, string originalFileName, IReadOnlyList<TargetFile> files, long? existingModId = null) =>
            throw new NotSupportedException();

        public void MarkInstalled(long installationId, long modVersionId) => throw new NotSupportedException();

        public void DiscardPending(long modVersionId) => throw new NotSupportedException();

        public int CleanupOrphans() => 0;

        public StoredArchive GetArchive(long modVersionId) => throw new NotSupportedException();

        public void SetEnabled(long installationId, long modVersionId, bool enabled) => throw new NotSupportedException();

        public UninstalledSnapshot RemoveInstalled(long installationId, long modVersionId) => throw new NotSupportedException();
    }
}
