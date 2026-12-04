using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using ObsidianMM.Core.Games;
using ObsidianMM.Games;
using ObsidianMM.Integration.Tests.Storage;
using ObsidianMM.Providers.Downloads;
using ObsidianMM.Providers.GitHub;

namespace ObsidianMM.Integration.Tests.Providers;

/// <summary>
/// Framework downloads from the framework's official GitHub releases: only stable releases, only the framework's own asset,
/// only from that repository's release-download address, and only when GitHub publishes a SHA-256 for the file, which the
/// downloaded file must match. Nothing here installs: the file then goes through My Mods' check, preview and consent.
/// </summary>
public sealed class FrameworkReleasesTests : StorageFixture
{
    private const string Api = "https://api.github.com/repos/UE4SS-RE/RE-UE4SS/releases?per_page=30";
    private const string V4Url = "https://github.com/UE4SS-RE/RE-UE4SS/releases/download/v4.0.0/UE4SS_v4.0.0.zip";
    private static readonly byte[] V4Bytes = Encoding.UTF8.GetBytes("ue4ss v4 archive bytes");

    private readonly FaultyHttp _http = new();

    private static FrameworkProfile Ue4ss => GameProfiles.BlackMythWukong.Frameworks.Single(f => f.Id == "ue4ss");

    private static string Sha(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    private GitHubFrameworkReleases Releases(long maxBytes = 1024 * 1024) => new(new HttpMessageInvoker(_http), Paths, maxBytes);

    private static string Asset(string name, string url, long size, string? digest) =>
        $$"""{"name":"{{name}}","size":{{size}},"browser_download_url":"{{url}}","digest":{{(digest is null ? "null" : "\"" + digest + "\"")}}}""";

    private static string Release(string tag, bool prerelease, bool draft, params string[] assets) =>
        $$"""{"tag_name":"{{tag}}","name":"{{tag}}","draft":{{(draft ? "true" : "false")}},"prerelease":{{(prerelease ? "true" : "false")}},"published_at":"2025-11-12T10:00:00Z","assets":[{{string.Join(",", assets)}}]}""";

    private void ReleasesJson(params string[] releases) => _http.Route = r => r.RequestUri!.AbsoluteUri == Api
        ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("[" + string.Join(",", releases) + "]", Encoding.UTF8, "application/json") }
        : new HttpResponseMessage(HttpStatusCode.NotFound);

    private void Standard(string digest) => ReleasesJson(
        Release("v4.0.0", false, false,
            Asset("zDEV-UE4SS_v4.0.0.zip", "https://github.com/UE4SS-RE/RE-UE4SS/releases/download/v4.0.0/zDEV-UE4SS_v4.0.0.zip", 9, "sha256:" + new string('1', 64)),
            Asset("UE4SS_v4.0.0.zip", V4Url, V4Bytes.Length, digest)),
        Release("experimental-latest", true, false, Asset("UE4SS_v4.0.0-1.zip", "https://github.com/UE4SS-RE/RE-UE4SS/releases/download/experimental-latest/UE4SS_v4.0.0-1.zip", 9, "sha256:" + new string('2', 64))),
        Release("v9.9.9", false, true, Asset("UE4SS_v9.9.9.zip", "https://github.com/UE4SS-RE/RE-UE4SS/releases/download/v9.9.9/UE4SS_v9.9.9.zip", 9, "sha256:" + new string('3', 64))),
        Release("v3.0.1", false, false, Asset("UE4SS_v3.0.1.zip", "https://github.com/UE4SS-RE/RE-UE4SS/releases/download/v3.0.1/UE4SS_v3.0.1.zip", 5, null)));

    [Fact]
    public void The_wukong_profile_names_each_frameworks_official_repository_and_asset()
    {
        var csharp = GameProfiles.BlackMythWukong.Frameworks.Single(f => f.Id == "csharploader");

        Assert.Equal("UE4SS-RE/RE-UE4SS", Ue4ss.ReleaseRepository);
        Assert.Matches(new Regex(Ue4ss.ReleaseAssetPattern!), "UE4SS_v4.0.0.zip");
        Assert.DoesNotMatch(new Regex(Ue4ss.ReleaseAssetPattern!), "zDEV-UE4SS_v4.0.0.zip");
        Assert.Equal("czastack/B1CSharpLoader", csharp.ReleaseRepository);
        Assert.Matches(new Regex(csharp.ReleaseAssetPattern!), "B1CSharpLoader-0.0.8.zip");
    }

    [Fact]
    public async Task Timeout_surfaces_as_provider_error()
    {
        _http.Route = _ => throw new TaskCanceledException("test timeout", new TimeoutException());

        await Assert.ThrowsAsync<FrameworkReleaseException>(() => Releases().ListAsync(Ue4ss, CancellationToken.None));
    }

    [Fact]
    public async Task Cancelling_a_release_list_stays_cancelled()
    {
        using var cancellation = new CancellationTokenSource();
        _http.Route = _ =>
        {
            cancellation.Cancel();
            throw new OperationCanceledException(cancellation.Token);
        };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Releases().ListAsync(Ue4ss, cancellation.Token));
    }

    [Fact]
    public async Task Release_list_over_cap_without_content_length_is_refused()
    {
        // A valid empty array with enough trailing whitespace to exceed the list budget.
        var bytes = Encoding.UTF8.GetBytes("[]" + new string(' ', 4 * 1024 * 1024));
        _http.Route = _ => FaultyHttp.StreamedResponse(new NonSeekableStream(bytes), length: null);

        await Assert.ThrowsAsync<FrameworkReleaseException>(() => Releases().ListAsync(Ue4ss, CancellationToken.None));
    }

    [Fact]
    public async Task Only_stable_releases_with_the_frameworks_own_asset_are_listed()
    {
        Standard("sha256:" + Sha(V4Bytes));

        var list = await Releases().ListAsync(Ue4ss, CancellationToken.None);

        Assert.Equal(new[] { "v4.0.0", "v3.0.1" }, list.Select(r => r.Tag));
        Assert.Equal("UE4SS_v4.0.0.zip", list[0].AssetName);
        Assert.Equal(Sha(V4Bytes), list[0].Sha256);
        Assert.True(list[0].CanDownload);
        Assert.Null(list[1].Sha256);
        Assert.False(list[1].CanDownload);
        var request = Assert.Single(_http.Requests);
        Assert.Equal(Api, request.Uri);
        Assert.Contains("application/vnd.github+json", request.Headers["Accept"], StringComparison.Ordinal);
        Assert.StartsWith("ObsidianMM", request.Headers["User-Agent"], StringComparison.Ordinal);
        Assert.False(request.Headers.ContainsKey("Authorization")); // No account, no token.
    }

    [Fact]
    public async Task An_asset_served_from_anywhere_but_the_repositorys_release_address_is_not_offered()
    {
        ReleasesJson(Release("v4.0.0", false, false,
            Asset("UE4SS_v4.0.0.zip", "https://example.com/UE4SS-RE/RE-UE4SS/releases/download/v4.0.0/UE4SS_v4.0.0.zip", 9, "sha256:" + new string('a', 64))));

        Assert.Empty(await Releases().ListAsync(Ue4ss, CancellationToken.None));
    }

    [Fact]
    public async Task A_framework_without_an_official_repository_offers_no_downloads()
    {
        var list = await Releases().ListAsync(Ue4ss with { ReleaseRepository = null }, CancellationToken.None);

        Assert.Empty(list);
        Assert.Empty(_http.Requests);
    }

    [Fact]
    public async Task Github_refusing_the_request_is_explained()
    {
        _http.Route = _ => new HttpResponseMessage(HttpStatusCode.Forbidden);

        var ex = await Assert.ThrowsAsync<FrameworkReleaseException>(() => Releases().ListAsync(Ue4ss, CancellationToken.None));

        Assert.Equal("GitHub didn't answer the release list (403). Try again later, or use the Official page.", ex.Message);
    }

    [Fact]
    public async Task A_download_that_matches_githubs_checksum_is_kept_and_returned()
    {
        Standard("sha256:" + Sha(V4Bytes));
        var release = (await Releases().ListAsync(Ue4ss, CancellationToken.None))[0];
        _http.Route = r => r.RequestUri!.AbsoluteUri switch
        {
            V4Url => new HttpResponseMessage(HttpStatusCode.Found) { Headers = { Location = new Uri("https://release-assets.githubusercontent.com/github-production-release-asset/1/UE4SS_v4.0.0.zip") } },
            _ when r.RequestUri!.Host == "release-assets.githubusercontent.com" => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(V4Bytes) },
            _ => new HttpResponseMessage(HttpStatusCode.NotFound),
        };

        var path = await Releases().DownloadAsync(Ue4ss, release, null, CancellationToken.None);

        Assert.Equal("UE4SS_v4.0.0.zip", Path.GetFileName(path));
        Assert.Equal(V4Bytes, File.ReadAllBytes(path));
        Assert.StartsWith(Paths.LibraryTempDirectory, path, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task A_download_that_does_not_match_githubs_checksum_is_deleted_and_refused()
    {
        Standard("sha256:" + new string('f', 64));
        var release = (await Releases().ListAsync(Ue4ss, CancellationToken.None))[0];
        _http.Route = r => r.RequestUri!.AbsoluteUri == V4Url
            ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(V4Bytes) }
            : new HttpResponseMessage(HttpStatusCode.NotFound);

        var ex = await Assert.ThrowsAsync<DownloadVerificationException>(() => Releases().DownloadAsync(Ue4ss, release, null, CancellationToken.None));

        Assert.Equal("The downloaded file doesn't match the SHA-256 that GitHub publishes for it, so it was deleted. Nothing was installed.", ex.Message);
        var folder = Path.Combine(Paths.LibraryTempDirectory, "downloads");
        Assert.False(Directory.Exists(folder) && Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Any());
    }

    [Fact]
    public async Task A_release_without_a_published_checksum_is_never_downloaded()
    {
        Standard("sha256:" + Sha(V4Bytes));
        var unchecked_ = (await Releases().ListAsync(Ue4ss, CancellationToken.None))[1];
        _http.Requests.Clear();

        var ex = await Assert.ThrowsAsync<DownloadVerificationException>(() => Releases().DownloadAsync(Ue4ss, unchecked_, null, CancellationToken.None));

        Assert.Equal("GitHub publishes no SHA-256 for this file, so ObsidianMM won't download it. Use the Official page and Check a framework archive instead.", ex.Message);
        Assert.Empty(_http.Requests);
    }

    [Fact]
    public async Task A_file_larger_than_the_limit_is_refused()
    {
        Standard("sha256:" + Sha(V4Bytes));
        var release = (await Releases(maxBytes: 4).ListAsync(Ue4ss, CancellationToken.None))[0];

        await Assert.ThrowsAsync<DownloadException>(() => Releases(maxBytes: 4).DownloadAsync(Ue4ss, release, null, CancellationToken.None));
    }
}
