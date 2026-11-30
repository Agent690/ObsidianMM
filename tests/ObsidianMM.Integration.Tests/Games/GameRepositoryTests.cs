using ObsidianMM.Core.Games;
using ObsidianMM.Infrastructure.Games;
using ObsidianMM.Integration.Tests.Storage;

namespace ObsidianMM.Integration.Tests.Games;

public sealed class GameRepositoryTests : StorageFixture
{
    private SqliteGameRepository CreateRepository()
    {
        var db = CreateDatabase();
        db.Migrate();
        return new SqliteGameRepository(db);
    }

    [Fact]
    public void Added_installation_round_trips()
    {
        var repo = CreateRepository();

        var added = repo.AddInstallation(GameFixture.Wukong, @"D:\SteamLibrary\steamapps\common\BlackMythWukong", DetectionSource.Steam, "42");

        var listed = Assert.Single(repo.ListInstallations());
        Assert.Equal(added, listed);
        Assert.Equal("black-myth-wukong", listed.AdapterId);
    }

    [Fact]
    public void Same_folder_cannot_be_added_twice_in_any_case()
    {
        var repo = CreateRepository();
        repo.AddInstallation(GameFixture.Wukong, @"D:\Games\Wukong", DetectionSource.Manual, null);

        var ex = Assert.Throws<InvalidOperationException>(() =>
            repo.AddInstallation(GameFixture.Wukong, @"d:\games\WUKONG", DetectionSource.Epic, null));
        Assert.Contains("already added", ex.Message, StringComparison.Ordinal);
        Assert.Single(repo.ListInstallations());
    }

    [Fact]
    public void Moving_updates_the_root_only_for_that_installation()
    {
        var repo = CreateRepository();
        var a = repo.AddInstallation(GameFixture.Wukong, @"D:\Old\Wukong", DetectionSource.Steam, null);

        repo.UpdateRoot(a.Id, @"E:\New\Wukong");

        Assert.Equal(@"E:\New\Wukong", Assert.Single(repo.ListInstallations()).RootPath);
        Assert.Throws<InvalidOperationException>(() => repo.UpdateRoot(999, @"F:\X"));
    }

    [Fact]
    public void Candidates_are_recorded_and_updated_not_duplicated()
    {
        var repo = CreateRepository();
        var candidate = new GameCandidate("black-myth-wukong", @"D:\X", [DetectionSource.Steam], null, InstallValidation.Valid(@"D:\X"));

        repo.RecordCandidates([candidate]);
        repo.RecordCandidates([candidate with { Validation = new InstallValidation(false, @"D:\X", ["gone"], null) }]);

        using var connection = CreateDatabase().Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*), MAX(state) FROM DetectionCandidates;";
        using var reader = command.ExecuteReader();
        reader.Read();
        Assert.Equal(1L, reader.GetInt64(0));
        Assert.Equal("rejected", reader.GetString(1));
    }
}
