using System.Net;
using ObsidianMM.Core.Games;
using ObsidianMM.Games;
using ObsidianMM.Integration.Tests.Storage;
using ObsidianMM.Providers.Downloads;
using ObsidianMM.Providers.GitHub;
using ObsidianMM.Providers.Nexus;

namespace ObsidianMM.Integration.Tests.Providers;

/// <summary>
/// BUG-030: when a server never answers, HttpClient's time-out surfaces as a TaskCanceledException that nobody asked for.
/// Each provider must turn that into its own plain error (which pages already show), and only the caller's own
/// cancellation may stay a cancellation.
/// </summary>
public sealed class NetworkTimeoutTests : StorageFixture
{
    private const string Cdn = "https://cf-files.nexus-cdn.com/files/123/Cloak.zip?md5=abc&expires=1";

    private static FrameworkProfile Ue4ss => GameProfiles.BlackMythWukong.Frameworks.Single(f => f.Id == "ue4ss");

    /// <summary>An HttpClient whose server never sends response headers, with a short time-out.</summary>
    private static HttpClient Stalled() => new(new NeverAnswers()) { Timeout = TimeSpan.FromMilliseconds(200) };

    [Fact]
    public async Task A_Nexus_api_time_out_becomes_a_Nexus_error()
    {
        using var http = Stalled();
        var api = new NexusApiClient(http, "1.0");

        var ex = await Assert.ThrowsAsync<NexusApiException>(() => api.ValidateAsync("key", CancellationToken.None));

        Assert.Contains("didn't respond in time", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_Nexus_api_call_the_caller_cancels_stays_a_cancellation()
    {
        using var http = new HttpClient(new NeverAnswers());
        using var cancel = new CancellationTokenSource();
        var api = new NexusApiClient(http, "1.0");

        var call = api.ValidateAsync("key", cancel.Token);
        await cancel.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => call);
    }

    [Fact]
    public async Task A_download_whose_server_never_answers_becomes_a_download_error()
    {
        using var http = Stalled();
        var downloader = new SafeDownloader(http, SafeDownloader.NexusHosts, 1000);

        var ex = await Assert.ThrowsAsync<DownloadException>(() =>
            downloader.DownloadAsync(new Uri(Cdn), Path.Combine(Root, "Cloak.zip.partial"), null, null, CancellationToken.None));

        Assert.Contains("didn't respond in time", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_release_list_time_out_becomes_a_release_error()
    {
        using var http = Stalled();
        var releases = new GitHubFrameworkReleases(http, Paths);

        var ex = await Assert.ThrowsAsync<FrameworkReleaseException>(() => releases.ListAsync(Ue4ss, CancellationToken.None));

        Assert.Contains("didn't respond in time", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_release_list_over_the_limit_is_refused_even_without_a_length_header()
    {
        // Valid JSON ("[]" padded with spaces) just over 4 MB, sent as a stream with no Content-Length.
        var body = new byte[(4 * 1024 * 1024) + 16];
        Array.Fill(body, (byte)' ');
        body[0] = (byte)'[';
        body[^1] = (byte)']';
        var releases = new GitHubFrameworkReleases(new HttpMessageInvoker(new Answers(() => new StreamContent(new UnknownLength(body)))), Paths);

        var ex = await Assert.ThrowsAsync<FrameworkReleaseException>(() => releases.ListAsync(Ue4ss, CancellationToken.None));

        Assert.Contains("larger than expected", ex.Message, StringComparison.Ordinal);
    }

    private sealed class NeverAnswers : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            throw new InvalidOperationException("Unreachable.");
        }
    }

    private sealed class Answers(Func<HttpContent> content) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content() });
    }

    /// <summary>A stream that cannot report its length, like a chunked HTTP response.</summary>
    private sealed class UnknownLength(byte[] bytes) : MemoryStream(bytes)
    {
        public override bool CanSeek => false;
    }
}
