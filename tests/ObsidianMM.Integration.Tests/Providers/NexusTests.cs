using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using ObsidianMM.Core.Downloads;
using ObsidianMM.Infrastructure.Downloads;
using ObsidianMM.Infrastructure.Storage;
using ObsidianMM.Integration.Tests.Storage;
using ObsidianMM.Providers.Downloads;
using ObsidianMM.Providers.Nexus;

namespace ObsidianMM.Integration.Tests.Providers;

/// <summary>
/// Nexus Mods integration against mocked HTTP only (TEST_PLAN.md): no request ever reaches the real Nexus Mods.
/// </summary>
public sealed class NexusTests : StorageFixture
{
    private const string ApiKey = "test-api-key-0123456789abcdef";
    private const string Cdn = "https://cf-files.nexus-cdn.com/files/123/Cloak.zip?md5=abc&expires=1";
    private static readonly byte[] Archive = Encoding.UTF8.GetBytes("PK fake archive bytes for testing only");

    private readonly FakeHttp _http = new();
    private readonly FakeSecrets _secrets = new();
    private readonly FakeClock _clock = new(DateTimeOffset.Parse("2026-11-30T12:00:00Z", System.Globalization.CultureInfo.InvariantCulture));
    private readonly SqliteDownloadJobStore _jobs;

    public NexusTests()
    {
        var db = CreateDatabase();
        db.Migrate();
        _jobs = new SqliteDownloadJobStore(db);
    }

    private NexusApiClient Api() => new(new HttpMessageInvoker(_http), "0.1.0-test", _clock);

    private NexusService Service(NexusApiClient? api = null, long maxBytes = 1024 * 1024) => new(
        api ?? Api(), new SafeDownloader(new HttpMessageInvoker(_http), SafeDownloader.NexusHosts, maxBytes), _secrets,
        new FileContentLibrary(Paths), _jobs, Paths, d => d == "blackmythwukong", _clock);

    private static HttpResponseMessage Json(string json, HttpStatusCode status = HttpStatusCode.OK)
    {
        var response = new HttpResponseMessage(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        response.Headers.TryAddWithoutValidation("x-rl-daily-remaining", "19990");
        response.Headers.TryAddWithoutValidation("x-rl-daily-reset", "2026-12-01 00:00:00 +0000");
        response.Headers.TryAddWithoutValidation("x-rl-hourly-remaining", "499");
        response.Headers.TryAddWithoutValidation("x-rl-hourly-reset", "2026-11-30 13:00:00 +0000");
        return response;
    }

    /// <summary>The MD5 Nexus Mods records for <see cref="Archive"/>, as <c>md5_search</c> reports it.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Security", "CA5351:Do Not Use Broken Cryptographic Algorithms", Justification = "Nexus Mods identifies files by MD5; this only mirrors its record.")]
    private static readonly string ArchiveMd5 = Convert.ToHexStringLower(System.Security.Cryptography.MD5.HashData(Archive));

    private static HttpResponseMessage Md5Match(long modId = 123, long fileId = 456) => Json($$$"""
        [{"mod":{"mod_id":{{{modId}}},"name":"Cloak","game_id":1},"file_details":{"file_id":{{{fileId}}},"name":"Main","size_in_bytes":{{{Archive.Length}}},"md5":"{{{ArchiveMd5}}}"}}]
        """);

    private void ServeNexus(long size = -1, string links = $$"""[{"name":"CDN","short_name":"cdn","URI":"{{Cdn}}"}]""",
        Func<HttpResponseMessage>? md5Search = null)
    {
        size = size < 0 ? Archive.Length : size;
        _http.Route = request => request.RequestUri!.AbsoluteUri switch
        {
            var u when u.EndsWith($"/games/blackmythwukong/mods/md5_search/{ArchiveMd5}.json", StringComparison.Ordinal) =>
                md5Search?.Invoke() ?? Md5Match(),
            var u when u.EndsWith("/users/validate.json", StringComparison.Ordinal) =>
                Json("""{"user_id":42,"key":"SHOULD-NOT-BE-KEPT","name":"Tester","is_premium":false,"is_supporter":false,"email":"x@y"}"""),
            var u when u.EndsWith("/games/blackmythwukong/mods/123.json", StringComparison.Ordinal) =>
                Json("""{"name":"Cloak","version":"1.0","author":"Someone","available":true}"""),
            var u when u.EndsWith("/games/blackmythwukong/mods/123/files.json", StringComparison.Ordinal) =>
                Json($$"""{"files":[{"file_id":456,"name":"Main","file_name":"Cloak.zip","version":"1.0","category_name":"MAIN","size_in_bytes":{{size}}}]}"""),
            var u when u.Contains("/download_link.json", StringComparison.Ordinal) => Json(links),
            var u when u.StartsWith("https://cf-files.nexus-cdn.com/", StringComparison.Ordinal) => Body(Archive, request),
            _ => new HttpResponseMessage(HttpStatusCode.NotFound),
        };
    }

    private static HttpResponseMessage Body(byte[] bytes, HttpRequestMessage request)
    {
        var from = request.Headers.Range?.Ranges.FirstOrDefault()?.From ?? 0;
        var response = new HttpResponseMessage(from > 0 ? HttpStatusCode.PartialContent : HttpStatusCode.OK)
        {
            Content = new ByteArrayContent(bytes[(int)from..]),
        };
        response.Headers.ETag = new EntityTagHeaderValue("\"v1\"");
        if (from > 0)
        {
            response.Content.Headers.ContentRange = new ContentRangeHeaderValue(from, bytes.Length - 1, bytes.Length);
        }

        return response;
    }

    private static NxmLink Link(string query = "?key=abcDEF123_-&expires=1900000000&user_id=42")
    {
        Assert.True(NxmLink.TryParse("nxm://blackmythwukong/mods/123/files/456" + query, out var link, out var error), error);
        return link!;
    }

    // ───────────────────────────── NXM links ─────────────────────────────

    [Fact]
    public void Nxm_link_is_parsed_strictly()
    {
        var link = Link();

        Assert.Equal("blackmythwukong", link.GameDomain);
        Assert.Equal(123, link.ModId);
        Assert.Equal(456, link.FileId);
        Assert.Equal("abcDEF123_-", link.Key);
        Assert.Equal(1900000000, link.Expires);
        Assert.Equal(42, link.UserId);
        Assert.Equal("nxm://blackmythwukong/mods/123/files/456", link.Redacted);
        Assert.DoesNotContain("abc", link.Redacted, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("")]
    [InlineData("https://www.nexusmods.com/blackmythwukong/mods/123")]
    [InlineData("nxm://blackmythwukong/mods/123")]
    [InlineData("nxm://black-myth/mods/1/files/2")]
    [InlineData("nxm://user:pass@blackmythwukong/mods/1/files/2")]
    [InlineData("nxm://blackmythwukong:80/mods/1/files/2")]
    [InlineData("nxm://blackmythwukong/mods/0/files/2")]
    [InlineData("nxm://blackmythwukong/mods/1/files/2/../../x")]
    [InlineData("nxm://blackmythwukong/mods/1/files/2?key=abc")]
    [InlineData("nxm://blackmythwukong/mods/1/files/2?key=a&key=b&expires=1")]
    [InlineData("nxm://blackmythwukong/mods/1/files/2?key=a b&expires=1")]
    [InlineData("nxm://blackmythwukong/mods/1/files/2?key=abc&expires=soon")]
    [InlineData("nxm://blackmythwukong/mods/1/files/2#fragment")]
    [InlineData("nxm://blackmythwukong/mods/99999999999999/files/2")]
    [InlineData("nxm://blackmythwukong/mods/1/files/2?key=abc%0A&expires=1")] // "$" also matched before a final newline (CQA-02)
    public void Malformed_nxm_links_are_refused(string text)
    {
        Assert.False(NxmLink.TryParse(text, out var link, out var error));
        Assert.Null(link);
        Assert.NotEmpty(error);
    }

    [Fact]
    public void Too_long_nxm_link_is_refused() =>
        Assert.False(NxmLink.TryParse("nxm://blackmythwukong/mods/1/files/2?x=" + new string('a', 3000), out _, out _));

    [Fact]
    public void Expiry_is_checked() =>
        Assert.True(Link("?key=abc&expires=1000").IsExpired(_clock.GetUtcNow()));

    // ───────────────────────────── API client ─────────────────────────────

    [Fact]
    public async Task Requests_identify_the_application_and_send_the_key_only_to_the_api_host()
    {
        ServeNexus();

        await Api().ValidateAsync(ApiKey, CancellationToken.None);

        var request = Assert.Single(_http.Requests);
        Assert.Equal("https://api.nexusmods.com/v1/users/validate.json", request.Uri);
        Assert.Equal(ApiKey, request.Header("apikey"));
        Assert.Equal("ObsidianMM", request.Header("Application-Name"));
        Assert.Equal("0.1.0-test", request.Header("Application-Version"));
    }

    [Fact]
    public async Task Rate_limit_headers_are_read()
    {
        ServeNexus();
        var api = Api();

        await api.ValidateAsync(ApiKey, CancellationToken.None);

        Assert.Equal(19990, api.LastRateLimit!.DailyRemaining);
        Assert.Equal(499, api.LastRateLimit.HourlyRemaining);
        Assert.Equal(new DateTimeOffset(2026, 11, 30, 13, 0, 0, TimeSpan.Zero), api.LastRateLimit.HourlyReset);
    }

    [Fact]
    public async Task Exhausted_quota_is_not_requested_again_until_reset()
    {
        _http.Route = _ =>
        {
            var r = Json("""{"message":"Rate limited"}""", HttpStatusCode.TooManyRequests);
            r.Headers.Remove("x-rl-daily-remaining");
            r.Headers.Remove("x-rl-hourly-remaining");
            r.Headers.TryAddWithoutValidation("x-rl-daily-remaining", "0");
            r.Headers.TryAddWithoutValidation("x-rl-hourly-remaining", "0");
            return r;
        };
        var api = Api();

        var first = await Assert.ThrowsAsync<NexusRateLimitedException>(() => api.ValidateAsync(ApiKey, CancellationToken.None));
        var second = await Assert.ThrowsAsync<NexusRateLimitedException>(() => api.ValidateAsync(ApiKey, CancellationToken.None));

        Assert.NotNull(first.RetryAfter);
        Assert.Single(_http.Requests); // the second call never left the PC
        _clock.Now = _clock.Now.AddHours(2);
        await Assert.ThrowsAsync<NexusRateLimitedException>(() => api.ValidateAsync(ApiKey, CancellationToken.None));
        Assert.Equal(2, _http.Requests.Count);
        Assert.NotNull(second);
    }

    [Fact]
    public async Task Revoked_key_is_reported_as_auth_failure()
    {
        _http.Route = _ => Json("""{"message":"Please provide a valid API Key"}""", HttpStatusCode.Unauthorized);

        await Assert.ThrowsAsync<NexusAuthException>(() => Api().ValidateAsync(ApiKey, CancellationToken.None));
    }

    [Fact]
    public async Task Redirects_from_the_api_are_never_followed()
    {
        _http.Route = _ =>
        {
            var r = new HttpResponseMessage(HttpStatusCode.Found);
            r.Headers.Location = new Uri("https://evil.example/steal");
            return r;
        };

        await Assert.ThrowsAsync<NexusApiException>(() => Api().ValidateAsync(ApiKey, CancellationToken.None));
        Assert.Single(_http.Requests);
        Assert.DoesNotContain(_http.Requests, r => r.Uri.Contains("evil", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Oversized_responses_are_refused()
    {
        _http.Route = _ => Json("\"" + new string('a', NexusApiClient.MaxResponseBytes + 10) + "\"");

        await Assert.ThrowsAsync<NexusApiException>(() => Api().ValidateAsync(ApiKey, CancellationToken.None));
    }

    [Fact]
    public async Task Server_messages_are_shortened_and_stripped_of_control_characters()
    {
        _http.Route = _ => Json("{\"message\":\"Bad\\u0007 " + new string('x', 500) + "\"}", HttpStatusCode.Forbidden);

        var ex = await Assert.ThrowsAsync<NexusApiException>(() => Api().GetModAsync(ApiKey, "blackmythwukong", 1, CancellationToken.None));

        Assert.DoesNotContain('\u0007', ex.Message);
        Assert.True(ex.Message.Length < 450);
    }

    [Fact]
    public async Task Mod_metadata_is_cached_and_download_links_are_not()
    {
        ServeNexus();
        var api = Api();

        await api.GetModAsync(ApiKey, "blackmythwukong", 123, CancellationToken.None);
        await api.GetModAsync(ApiKey, "blackmythwukong", 123, CancellationToken.None);
        await api.GetDownloadLinksAsync(ApiKey, "blackmythwukong", 123, 456, "k", 1, CancellationToken.None);
        await api.GetDownloadLinksAsync(ApiKey, "blackmythwukong", 123, 456, "k", 1, CancellationToken.None);

        Assert.Single(_http.Requests, r => r.Uri.EndsWith("/mods/123.json", StringComparison.Ordinal));
        Assert.Equal(2, _http.Requests.Count(r => r.Uri.Contains("download_link", StringComparison.Ordinal)));

        _clock.Now = _clock.Now + NexusApiClient.CacheLifetime + TimeSpan.FromSeconds(1);
        await api.GetModAsync(ApiKey, "blackmythwukong", 123, CancellationToken.None);
        Assert.Equal(2, _http.Requests.Count(r => r.Uri.EndsWith("/mods/123.json", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task Etag_revalidation_reuses_the_cached_body_on_304()
    {
        var calls = 0;
        _http.Route = request =>
        {
            calls++;
            if (request.Headers.TryGetValues("If-None-Match", out var tags) && tags.Contains("\"v1\""))
            {
                return new HttpResponseMessage(HttpStatusCode.NotModified);
            }

            var r = Json("""{"name":"Cloak","available":true}""");
            r.Headers.ETag = new EntityTagHeaderValue("\"v1\"");
            return r;
        };
        var api = Api();
        await api.GetModAsync(ApiKey, "blackmythwukong", 7, CancellationToken.None);
        _clock.Now = _clock.Now + NexusApiClient.CacheLifetime + TimeSpan.FromSeconds(1);

        var mod = await api.GetModAsync(ApiKey, "blackmythwukong", 7, CancellationToken.None);

        Assert.Equal("Cloak", mod.Name);
        Assert.Equal(2, calls);
    }

    [Fact]
    public async Task Non_premium_without_nxm_key_gets_a_clear_message()
    {
        _http.Route = _ => Json("""{"message":"You don't have permission to get download links from the API without visiting nexusmods.com - this is for premium users only."}""",
            HttpStatusCode.Forbidden);

        var ex = await Assert.ThrowsAsync<NexusApiException>(() =>
            Api().GetDownloadLinksAsync(ApiKey, "blackmythwukong", 1, 2, null, null, CancellationToken.None));

        Assert.Contains("Mod Manager Download", ex.Message, StringComparison.Ordinal);
    }

    // ───────────────────────────── Downloader ─────────────────────────────

    [Theory]
    [InlineData("https://cf-files.nexus-cdn.com/a.zip", true)]
    [InlineData("https://supporter-files.nexus-cdn.com/a.zip", true)]
    [InlineData("https://files.nexusmods.com/a.zip", true)]
    [InlineData("https://unlisted.nexus-cdn.com/a.zip", false)]
    [InlineData("https://unlisted.nexusmods.com/a.zip", false)]
    [InlineData("http://cf-files.nexus-cdn.com/a.zip", false)]
    [InlineData("https://nexus-cdn.com.evil.example/a.zip", false)]
    [InlineData("https://evilnexus-cdn.com/a.zip", false)]
    [InlineData("https://user@cf-files.nexus-cdn.com/a.zip", false)]
    [InlineData("https://cf-files.nexus-cdn.com:8443/a.zip", false)]
    public void Only_https_nexus_hosts_are_allowed(string url, bool allowed) =>
        Assert.Equal(allowed, new SafeDownloader(new HttpMessageInvoker(_http), SafeDownloader.NexusHosts, 100).IsAllowed(new Uri(url)));

    [Fact]
    public async Task Redirect_to_a_foreign_host_is_not_followed()
    {
        _http.Route = _ =>
        {
            var r = new HttpResponseMessage(HttpStatusCode.Redirect);
            r.Headers.Location = new Uri("https://evil.example/file.zip");
            return r;
        };
        var partial = Path.Combine(Root, "dl", "a.part");

        await Assert.ThrowsAsync<DownloadException>(() =>
            new SafeDownloader(new HttpMessageInvoker(_http), SafeDownloader.NexusHosts, 1000).DownloadAsync(new Uri(Cdn), partial, null, null, CancellationToken.None));

        Assert.Single(_http.Requests);
        Assert.False(File.Exists(partial));
    }

    [Fact]
    public async Task Download_never_sends_the_api_key()
    {
        _http.Route = r => Body(Archive, r);

        await new SafeDownloader(new HttpMessageInvoker(_http), SafeDownloader.NexusHosts, 1000)
            .DownloadAsync(new Uri(Cdn), Path.Combine(Root, "dl", "a.part"), Archive.Length, null, CancellationToken.None);

        Assert.Null(Assert.Single(_http.Requests).Header("apikey"));
    }

    [Fact]
    public async Task Partial_download_resumes_with_a_range_request()
    {
        var partial = Path.Combine(Root, "dl", "a.part");
        Directory.CreateDirectory(Path.GetDirectoryName(partial)!);
        File.WriteAllBytes(partial, Archive[..10]);
        File.WriteAllText(partial + ".json", System.Text.Json.JsonSerializer.Serialize(PartialRecord(Archive.Length, "\"v1\"")));
        _http.Route = r => Body(Archive, r);

        var length = await new SafeDownloader(new HttpMessageInvoker(_http), SafeDownloader.NexusHosts, 1000)
            .DownloadAsync(new Uri(Cdn), partial, Archive.Length, null, CancellationToken.None);

        Assert.Equal(Archive.Length, length);
        Assert.Equal(Archive, File.ReadAllBytes(partial));
        var sent = Assert.Single(_http.Requests);
        Assert.Equal(10, sent.RangeFrom);
        Assert.Equal("\"v1\"", sent.Header("If-Range")); // only continues the same file
        Assert.False(File.Exists(partial + ".json"));
    }

    [Fact]
    public async Task Partial_without_a_record_is_not_resumed()
    {
        var partial = Path.Combine(Root, "dl", "a.part");
        Directory.CreateDirectory(Path.GetDirectoryName(partial)!);
        File.WriteAllBytes(partial, Encoding.UTF8.GetBytes("someone else's bytes"));
        _http.Route = r => Body(Archive, r);

        await new SafeDownloader(new HttpMessageInvoker(_http), SafeDownloader.NexusHosts, 1000)
            .DownloadAsync(new Uri(Cdn), partial, Archive.Length, null, CancellationToken.None);

        Assert.Null(Assert.Single(_http.Requests).RangeFrom);
        Assert.Equal(Archive, File.ReadAllBytes(partial));
    }

    [Fact]
    public async Task Partial_recorded_for_another_size_is_restarted()
    {
        var partial = Path.Combine(Root, "dl", "a.part");
        Directory.CreateDirectory(Path.GetDirectoryName(partial)!);
        File.WriteAllBytes(partial, Archive[..10]);
        File.WriteAllText(partial + ".json", System.Text.Json.JsonSerializer.Serialize(PartialRecord(999, "\"v1\"")));
        _http.Route = r => Body(Archive, r);

        await new SafeDownloader(new HttpMessageInvoker(_http), SafeDownloader.NexusHosts, 1000)
            .DownloadAsync(new Uri(Cdn), partial, Archive.Length, null, CancellationToken.None);

        Assert.Null(Assert.Single(_http.Requests).RangeFrom);
        Assert.Equal(Archive, File.ReadAllBytes(partial));
    }

    [Fact]
    public async Task Server_that_changed_the_file_restarts_the_download()
    {
        var partial = Path.Combine(Root, "dl", "a.part");
        Directory.CreateDirectory(Path.GetDirectoryName(partial)!);
        File.WriteAllBytes(partial, Archive[..10]);
        File.WriteAllText(partial + ".json", System.Text.Json.JsonSerializer.Serialize(PartialRecord(Archive.Length, "\"old\"")));
        _http.Route = _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(Archive) }; // If-Range failed: full body

        var length = await new SafeDownloader(new HttpMessageInvoker(_http), SafeDownloader.NexusHosts, 1000)
            .DownloadAsync(new Uri(Cdn), partial, Archive.Length, null, CancellationToken.None);

        Assert.Equal(Archive.Length, length);
        Assert.Equal(Archive, File.ReadAllBytes(partial)); // replaced, not appended
    }

    private static PartialInfo PartialRecord(long length, string? etag) =>
        new(length, etag, null, Convert.ToHexStringLower(SHA256.HashData(
            Encoding.UTF8.GetBytes(new Uri(Cdn).GetLeftPart(UriPartial.Path)))));

    [Theory]
    [InlineData("different validator")]
    [InlineData("different total")]
    [InlineData("no validator")]
    public async Task Ambiguous_partial_identity_restarts_without_appending(string reason)
    {
        var partial = Path.Combine(Root, "dl", "a.part");
        Directory.CreateDirectory(Path.GetDirectoryName(partial)!);
        File.WriteAllBytes(partial, new byte[10]);
        File.WriteAllText(partial + ".json", System.Text.Json.JsonSerializer.Serialize(
            PartialRecord(Archive.Length, reason == "no validator" ? null : "\"v1\"")));
        _http.Route = request =>
        {
            var response = Body(Archive, request);
            if (request.Headers.Range is not null)
            {
                if (reason == "different validator")
                {
                    response.Headers.ETag = new EntityTagHeaderValue("\"v2\"");
                }
                else
                {
                    response.Content.Headers.ContentRange = new ContentRangeHeaderValue(10, Archive.Length - 1, Archive.Length + 1);
                }
            }

            return response;
        };

        await new SafeDownloader(new HttpMessageInvoker(_http), SafeDownloader.NexusHosts, 1000)
            .DownloadAsync(new Uri(Cdn), partial, Archive.Length, null, CancellationToken.None);

        Assert.Equal(Archive, File.ReadAllBytes(partial));
        Assert.Equal(reason == "no validator" ? 1 : 2, _http.Requests.Count);
        Assert.Null(_http.Requests.Last().RangeFrom);
    }

    [Fact]
    public async Task More_data_than_expected_is_discarded()
    {
        _http.Route = r => Body(Archive, r);
        var partial = Path.Combine(Root, "dl", "a.part");

        await Assert.ThrowsAsync<DownloadException>(() => new SafeDownloader(new HttpMessageInvoker(_http), SafeDownloader.NexusHosts, 1000)
            .DownloadAsync(new Uri(Cdn), partial, 5, null, CancellationToken.None));

        Assert.False(File.Exists(partial));
    }

    [Fact]
    public async Task Size_limit_is_enforced_while_streaming()
    {
        _http.Route = r => Body(Archive, r);

        await Assert.ThrowsAsync<DownloadException>(() => new SafeDownloader(new HttpMessageInvoker(_http), SafeDownloader.NexusHosts, 10)
            .DownloadAsync(new Uri(Cdn), Path.Combine(Root, "dl", "a.part"), null, null, CancellationToken.None));
    }

    [Fact]
    public async Task Expired_cdn_link_is_reported()
    {
        _http.Route = _ => new HttpResponseMessage(HttpStatusCode.Gone);

        await Assert.ThrowsAsync<DownloadLinkExpiredException>(() => new SafeDownloader(new HttpMessageInvoker(_http), SafeDownloader.NexusHosts, 1000)
            .DownloadAsync(new Uri(Cdn), Path.Combine(Root, "dl", "a.part"), null, null, CancellationToken.None));
    }

    // ───────────────────────────── Service ─────────────────────────────

    [Fact]
    public async Task Connect_stores_the_key_only_after_nexus_accepts_it()
    {
        _http.Route = _ => Json("{}", HttpStatusCode.Unauthorized);
        await Assert.ThrowsAsync<NexusAuthException>(() => Service().ConnectAsync(ApiKey, CancellationToken.None));
        Assert.False(_secrets.TryGet(NexusService.ApiKeySecret, out _));

        ServeNexus();
        var user = await Service().ConnectAsync("  " + ApiKey + "  ", CancellationToken.None);

        Assert.Equal("Tester", user.Name);
        Assert.True(_secrets.TryGet(NexusService.ApiKeySecret, out var stored));
        Assert.Equal(ApiKey, stored);
        Assert.Equal("Tester", Service().AccountSummary);
    }

    [Fact]
    public async Task Obviously_wrong_keys_are_refused_without_a_request()
    {
        await Assert.ThrowsAsync<ArgumentException>(() => Service().ConnectAsync("short", CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentException>(() => Service().ConnectAsync("has a space inside it 1234567", CancellationToken.None));
        Assert.Empty(_http.Requests);
    }

    [Fact]
    public async Task Revoked_key_is_removed_on_recheck()
    {
        _secrets.Set(NexusService.ApiKeySecret, ApiKey);
        _http.Route = _ => Json("{}", HttpStatusCode.Unauthorized);

        await Assert.ThrowsAsync<NexusAuthException>(() => Service().RecheckAsync(CancellationToken.None));

        Assert.False(Service().IsConnected);
    }

    [Fact]
    public async Task Nothing_is_downloaded_without_a_connected_account()
    {
        ServeNexus();

        await Assert.ThrowsAsync<NexusAuthException>(() => Service().DownloadAsync(Link(), null, null, CancellationToken.None));
        Assert.Empty(_http.Requests);
    }

    [Fact]
    public async Task Nxm_download_lands_in_the_library_with_a_redacted_job_record()
    {
        _secrets.Set(NexusService.ApiKeySecret, ApiKey);
        ServeNexus();

        var result = await Service().DownloadAsync(Link(), null, null, CancellationToken.None);

        Assert.Equal("Cloak.zip", result.FileName);
        Assert.Equal("Cloak", result.ModName);
        Assert.Equal(Archive, File.ReadAllBytes(result.LibraryPath));
        Assert.Contains(_http.Requests, r => r.Uri.Contains("download_link.json?key=abcDEF123_-&expires=1900000000", StringComparison.Ordinal));
        var job = Assert.Single(_jobs.ListRecent(5));
        Assert.Equal(DownloadState.Completed, job.State);
        Assert.Equal(result.Archive.Sha256, job.ArchiveSha256);
        Assert.Equal("nxm://blackmythwukong/mods/123/files/456", job.Source);
        Assert.DoesNotContain("key", job.Source, StringComparison.Ordinal);
        Assert.Empty(Directory.GetFiles(Paths.LibraryTempDirectory, "*", SearchOption.AllDirectories));
        Assert.Equal("nexus:blackmythwukong:123:456", job.TargetKey);
    }

    // ───────────────────────────── S04: verification against Nexus's MD5 (RISK-005) ─────────────────────────────

    [Fact]
    public async Task A_download_is_verified_against_the_MD5_Nexus_records_for_this_file()
    {
        _secrets.Set(NexusService.ApiKeySecret, ApiKey);
        ServeNexus();

        var result = await Service().DownloadAsync(Link(), null, null, CancellationToken.None);

        Assert.True(result.VerifiedByNexus);
        Assert.Contains(_http.Requests, r => r.Uri.EndsWith($"/mods/md5_search/{ArchiveMd5}.json", StringComparison.Ordinal));
        Assert.Null(Assert.Single(_jobs.ListRecent(5)).Error);
    }

    [Theory]
    [InlineData(404, 0)]   // Nexus Mods has no file with this MD5: the bytes are not what was uploaded
    [InlineData(200, 999)] // the MD5 belongs to a different file
    public async Task A_download_Nexus_does_not_confirm_is_deleted_and_not_imported(int status, long otherFileId)
    {
        _secrets.Set(NexusService.ApiKeySecret, ApiKey);
        ServeNexus(md5Search: () => status == 404
            ? Json("""{"message":"No File found with this hash"}""", HttpStatusCode.NotFound)
            : Md5Match(fileId: otherFileId));

        var ex = await Assert.ThrowsAsync<DownloadVerificationException>(() => Service().DownloadAsync(Link(), null, null, CancellationToken.None));

        Assert.Contains("MD5", ex.Message, StringComparison.Ordinal);
        Assert.Empty(Directory.EnumerateFiles(Paths.LibraryRoot, "*.zip", SearchOption.AllDirectories)); // nothing imported
        Assert.False(File.Exists(Service().PartialPath(Link())));                                           // nothing kept to resume
        Assert.Equal(DownloadState.Failed, Assert.Single(_jobs.ListRecent(5)).State);
    }

    [Fact]
    public async Task When_Nexus_cannot_confirm_the_file_it_is_kept_and_marked_not_verified()
    {
        _secrets.Set(NexusService.ApiKeySecret, ApiKey);
        ServeNexus(md5Search: () => Json("""{"message":"Internal error"}""", HttpStatusCode.InternalServerError));

        var result = await Service().DownloadAsync(Link(), null, null, CancellationToken.None);

        Assert.False(result.VerifiedByNexus);
        Assert.Equal(Archive, File.ReadAllBytes(result.LibraryPath));
        var job = Assert.Single(_jobs.ListRecent(5));
        Assert.Equal(DownloadState.Completed, job.State);
        Assert.Contains("not verified", job.Error, StringComparison.OrdinalIgnoreCase);
    }

    // ───────────────────────────── S04: streaming and stalls (RISK-005, roadmap) ─────────────────────────────

    [Fact]
    public async Task A_stalled_download_stops_after_the_read_timeout_and_keeps_what_arrived()
    {
        var partial = Path.Combine(Root, "stall.part");
        using var http = new HttpClient(new StreamHandler(() => new SlowStream(total: 256 * 1024, stallAfter: 64 * 1024), 256 * 1024)); // as the app uses it
        var downloader = new SafeDownloader(http, SafeDownloader.NexusHosts, 1024 * 1024, readTimeout: TimeSpan.FromSeconds(1));
        using var testLimit = new CancellationTokenSource(TimeSpan.FromSeconds(20));

        var ex = await Assert.ThrowsAsync<DownloadException>(() => downloader.DownloadAsync(new Uri(Cdn), partial, 256 * 1024, null, testLimit.Token));

        Assert.False(testLimit.IsCancellationRequested); // stopped by the read timeout, not by the test's own limit
        Assert.Contains("stalled", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(64 * 1024, new FileInfo(partial).Length); // kept, so the next attempt resumes from there
    }

    [Fact]
    public async Task A_download_is_streamed_so_the_size_limit_stops_it_early()
    {
        var body = new SlowStream(total: 64L * 1024 * 1024, stallAfter: long.MaxValue);
        using var http = new HttpClient(new StreamHandler(() => body, length: null)); // as the app uses it
        var downloader = new SafeDownloader(http, SafeDownloader.NexusHosts, maxBytes: 1024 * 1024);

        await Assert.ThrowsAsync<DownloadException>(() =>
            downloader.DownloadAsync(new Uri(Cdn), Path.Combine(Root, "big.part"), null, null, CancellationToken.None));

        Assert.True(body.Served < 8L * 1024 * 1024, $"The server sent {body.Served / (1024 * 1024)} MiB before the 1 MiB limit stopped it.");
    }

    [Fact]
    public async Task Unsupported_game_links_are_not_opened()
    {
        _secrets.Set(NexusService.ApiKeySecret, ApiKey);
        Assert.True(NxmLink.TryParse("nxm://skyrimspecialedition/mods/1/files/2", out var link, out _));

        await Assert.ThrowsAsync<NotSupportedException>(() => Service().DownloadAsync(link!, null, null, CancellationToken.None));
        Assert.Empty(_http.Requests);
    }

    [Fact]
    public async Task Expired_nxm_link_is_refused_before_any_request()
    {
        _secrets.Set(NexusService.ApiKeySecret, ApiKey);

        await Assert.ThrowsAsync<DownloadLinkExpiredException>(() => Service().DownloadAsync(Link("?key=abc&expires=1000"), null, null, CancellationToken.None));
        Assert.Empty(_http.Requests);
    }

    [Fact]
    public async Task Cdn_links_outside_the_allowlist_are_never_contacted()
    {
        _secrets.Set(NexusService.ApiKeySecret, ApiKey);
        ServeNexus(links: """[{"name":"Evil","short_name":"e","URI":"https://evil.example/Cloak.zip"}]""");

        await Assert.ThrowsAsync<DownloadException>(() => Service().DownloadAsync(Link(), null, null, CancellationToken.None));

        Assert.DoesNotContain(_http.Requests, r => r.Uri.Contains("evil", StringComparison.Ordinal));
        Assert.Equal(DownloadState.Waiting, Assert.Single(_jobs.ListRecent(5)).State);
    }

    [Fact]
    public async Task Interrupted_download_resumes_on_the_next_click()
    {
        _secrets.Set(NexusService.ApiKeySecret, ApiKey);
        ServeNexus();
        var cut = true;
        var inner = _http.Route;
        _http.Route = r =>
        {
            if (cut && r.RequestUri!.Host.EndsWith("nexus-cdn.com", StringComparison.Ordinal))
            {
                cut = false;
                var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(Archive[..12]) };
                response.Headers.ETag = new EntityTagHeaderValue("\"v1\"");
                return response;
            }

            return inner!(r);
        };

        await Assert.ThrowsAsync<DownloadException>(() => Service().DownloadAsync(Link(), null, null, CancellationToken.None));
        var result = await Service().DownloadAsync(Link(), null, null, CancellationToken.None);

        Assert.Equal(Archive, File.ReadAllBytes(result.LibraryPath));
        Assert.Equal(12, _http.Requests.Last(r => r.Uri.Contains("nexus-cdn", StringComparison.Ordinal)).RangeFrom);
    }

    [Fact]
    public void Disconnect_forgets_the_key()
    {
        _secrets.Set(NexusService.ApiKeySecret, ApiKey);

        Service().Disconnect();

        Assert.False(_secrets.TryGet(NexusService.ApiKeySecret, out _));
    }

    [Theory]
    [InlineData("Cloak.zip", "Cloak.zip")]
    [InlineData(@"..\..\evil.zip", "evil.zip")]
    [InlineData("a/b/c.7z", "c.7z")]
    [InlineData("CON.zip", "nexus-123-456.zip")]
    [InlineData("", "nexus-123-456.bin")]
    [InlineData("bad<name>?.zip", "badname.zip")]
    // BUG-046: Windows reads the part before the first dot, so CON.tar.gz is the console device on Windows 10.
    [InlineData("CON.tar.gz", "nexus-123-456.gz")]
    [InlineData("nul.mod.zip", "nexus-123-456.zip")]
    [InlineData("CONIN$.zip", "nexus-123-456.zip")]
    [InlineData("conout$.7z", "nexus-123-456.7z")]
    [InlineData("COM0.zip", "nexus-123-456.zip")]
    [InlineData("LPT\u00B9.zip", "nexus-123-456.zip")]
    [InlineData("NUL .zip", "nexus-123-456.zip")]
    // BUG-046: removing characters must not leave a trailing dot or space, which Windows drops silently.
    [InlineData("mod.zip .", "mod.zip")]
    [InlineData("mod.zip. ?", "mod.zip")]
    public void Download_file_names_are_made_safe(string name, string expected) =>
        Assert.Equal(expected, NexusService.SafeFileName(name, Link()));

    [Fact]
    public void Browser_fallback_points_to_the_files_tab() =>
        Assert.Equal("https://www.nexusmods.com/blackmythwukong/mods/123?tab=files", NexusService.BrowserFallback("blackmythwukong", 123).AbsoluteUri);

    [Fact]
    public void Interrupted_jobs_wait_for_a_fresh_link_after_restart()
    {
        var job = _jobs.Create("nexus", "nxm://g/mods/1/files/2", "a.zip", 10);
        _jobs.Update(job.Id, DownloadState.Running, 5);

        Assert.Equal(1, _jobs.ReconcileAfterRestart());
        Assert.Equal(DownloadState.Waiting, Assert.Single(_jobs.ListRecent(5)).State);
    }

    // ───────────────────────────── Fakes ─────────────────────────────

    private sealed record Sent(string Uri, Dictionary<string, string> Headers, long? RangeFrom)
    {
        public string? Header(string name) => Headers.TryGetValue(name, out var v) ? v : null;
    }

    private sealed class FakeHttp : HttpMessageHandler
    {
        public Func<HttpRequestMessage, HttpResponseMessage>? Route { get; set; }

        public List<Sent> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(new Sent(
                request.RequestUri!.AbsoluteUri,
                request.Headers.ToDictionary(h => h.Key, h => string.Join(",", h.Value), StringComparer.OrdinalIgnoreCase),
                request.Headers.Range?.Ranges.FirstOrDefault()?.From));
            return Task.FromResult(Route?.Invoke(request) ?? new HttpResponseMessage(HttpStatusCode.NotFound));
        }
    }

    /// <summary>Serves one streamed body for every request, the way a CDN does.</summary>
    private sealed class StreamHandler(Func<Stream> body, long? length) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(body()) };
            response.Content.Headers.ContentLength = length;
            return Task.FromResult(response);
        }
    }

    /// <summary>Zero bytes up to <c>total</c>; after <c>stallAfter</c> bytes it sends nothing until cancelled.</summary>
    private sealed class SlowStream(long total, long stallAfter) : Stream
    {
        public long Served { get; private set; }

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position { get => Served; set => throw new NotSupportedException(); }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException("Only asynchronous reads are expected.");

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (Served >= stallAfter)
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
            }

            var count = (int)Math.Min(buffer.Length, Math.Min(total, stallAfter) - Served);
            buffer.Span[..count].Clear();
            Served += count;
            return count;
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    private sealed class FakeSecrets : Core.Storage.ISecretStore
    {
        private readonly Dictionary<string, string> _values = [];

        public void Set(string name, string secret) => _values[name] = secret;

        public bool TryGet(string name, out string secret)
        {
            if (_values.TryGetValue(name, out var value))
            {
                secret = value;
                return true;
            }

            secret = string.Empty;
            return false;
        }

        public bool Remove(string name) => _values.Remove(name);
    }

    private sealed class FakeClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
