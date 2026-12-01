using ObsidianMM.Core.Diagnostics;
using ObsidianMM.Core.Games;

namespace ObsidianMM.Core.Tests;

public class DiagnosticsTests
{
    private static readonly RedactionContext Pc = new("Hanuman", @"C:\Users\Hanuman", "MONKEY-PC");

    private static string Redact(string text) => LogRedactor.Redact(text, Pc);

    // ───────────────────────────── Redaction ─────────────────────────────

    [Theory]
    [InlineData(@"Opened C:\Users\Hanuman\Downloads\Cool.zip", @"Opened %USERPROFILE%\Downloads\Cool.zip")]
    [InlineData(@"Copied from D:\Users\someone.else\Desktop\a.zip", @"Copied from D:\Users\<user>\Desktop\a.zip")]
    [InlineData("Signed in as hanuman on MONKEY-PC", "Signed in as <user> on <pc>")]
    [InlineData(@"Saves in b1\Saved\SaveGames\76561198131605569\ArchiveSaveFile.1.sav", @"Saves in b1\Saved\SaveGames\<steam-id>\ArchiveSaveFile.1.sav")]
    [InlineData("Contact me at someone@example.com", "Contact me at <email>")]
    [InlineData("apikey=Abc123SecretKeyValue&game=x", "apikey=<redacted>&game=x")]
    [InlineData("Authorization: Bearer eyJhbGciOiJIUzI1NiJ9.payload.sig", "Authorization: Bearer <redacted>")]
    [InlineData("nxm://blackmythwukong/mods/9/files/20?key=abcDEF123&expires=1700000000&user_id=42", "nxm://blackmythwukong/mods/9/files/20?<redacted>")]
    [InlineData("GET https://cf-files.nexusmods.com/cdn/9/20/Cool.zip?md5=QWERTY&expires=1", "GET https://cf-files.nexusmods.com/cdn/9/20/Cool.zip?<redacted>")]
    [InlineData("token: AbCdEfGh1234567890ZyXwVuTsRqPoNmLk", "token: <redacted>")]
    [InlineData("Key AbCdEfGh1234567890ZyXwVuTsRqPoNmLkJiH was rejected", "Key <redacted> was rejected")]
    public void Personal_and_secret_data_is_removed(string input, string expected) => Assert.Equal(expected, Redact(input));

    [Theory]
    [InlineData("Archive 3f5a0e4c1b2d9a8f7e6d5c4b3a2f1e0d9c8b7a6f5e4d3c2b1a0f9e8d7c6b5a4f installed")]
    [InlineData(@"Installed b1\Content\Paks\~mods\BetterCameraAndInterfaceImprovements_P.pak")]
    [InlineData("Opened https://www.nexusmods.com/blackmythwukong/mods/42")]
    [InlineData("Verification passed on build 17000001")]
    public void Useful_diagnostic_data_is_kept(string input) => Assert.Equal(input, Redact(input));

    [Fact]
    public void Control_characters_cannot_forge_extra_log_lines()
    {
        var result = Redact("ok\r\n2026-01-01 ERROR [app] forged");

        Assert.DoesNotContain('\n', result);
        Assert.DoesNotContain('\r', result);
    }

    [Fact]
    public void Short_or_missing_names_are_not_used_as_patterns()
    {
        var context = new RedactionContext("a", null, null);

        Assert.Equal("a cat ate a banana", LogRedactor.Redact("a cat ate a banana", context));
        Assert.Equal(string.Empty, LogRedactor.Redact(null, context));
    }

    // ───────────────────────────── Save locations ─────────────────────────────

    [Fact]
    public void Save_roots_resolve_their_tokens()
    {
        var profile = new GameProfile("g", "G", null, [], [], [], "Mods", false)
        {
            SaveRoots = [new("game", @"{GameRoot}\Saved", "Game"), new("appdata", @"{LocalAppData}\G\Saved", "AppData")],
        };

        var roots = SaveRoots.Resolve(profile, Path.Combine(Path.GetTempPath(), "Game"), Path.Combine(Path.GetTempPath(), "Local"));

        Assert.Equal(Path.Combine(Path.GetTempPath(), "Game", "Saved"), roots[0].Path);
        Assert.Equal(Path.Combine(Path.GetTempPath(), "Local", "G", "Saved"), roots[1].Path);
        Assert.False(roots[0].Exists);
    }

    [Theory]
    [InlineData(@"..\evil.sav")]
    [InlineData(@"sub\..\..\evil.sav")]
    [InlineData(@"C:\Windows\evil.sav")]
    [InlineData(@"\evil.sav")]
    [InlineData("save.sav:stream")]
    [InlineData("save.sav.")]
    [InlineData("save.sav ")]
    [InlineData("")]
    [InlineData("a\u0001b.sav")]
    public void Unsafe_manifest_paths_are_refused(string relative) =>
        Assert.Null(SaveRoots.SafeTarget(Path.Combine(Path.GetTempPath(), "Saves"), relative));

    [Fact]
    public void Safe_manifest_paths_stay_inside_the_save_folder()
    {
        var root = Path.Combine(Path.GetTempPath(), "Saves");

        Assert.Equal(Path.Combine(root, "76561198000000000", "ArchiveSaveFile.1.sav"), SaveRoots.SafeTarget(root, @"76561198000000000\ArchiveSaveFile.1.sav"));
    }

    // ───────────────────────────── Pre-launch ─────────────────────────────

    private static DoctorFinding Finding(FindingSeverity severity, string title) => new(title, severity, title, "why", [], FindingAction.None, null);

    [Fact]
    public void Launch_is_blocked_by_blockers_and_a_running_game_but_not_by_warnings()
    {
        var clean = new DoctorReport(DateTimeOffset.UtcNow, [Finding(FindingSeverity.Warning, "Low space"), Finding(FindingSeverity.Info, "Note")]);
        var blocked = new DoctorReport(DateTimeOffset.UtcNow, [Finding(FindingSeverity.Blocker, "Files missing")]);

        var ok = PreLaunch.Evaluate(clean, gameRunning: false);
        Assert.True(ok.CanLaunch);
        Assert.Equal(new[] { "Low space" }, ok.Warnings);

        Assert.Equal(new[] { "Files missing" }, PreLaunch.Evaluate(blocked, gameRunning: false).Blockers);
        Assert.Equal("The game is already running.", PreLaunch.Evaluate(clean, gameRunning: true).Blockers.Single());
        Assert.False(PreLaunch.Evaluate(clean, gameRunning: true).CanLaunch);
    }
}
