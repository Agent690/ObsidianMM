using System.Net;

namespace ObsidianMM.Integration.Tests.Providers;

internal sealed record Sent(string Uri, Dictionary<string, string> Headers, long? RangeFrom)
{
    public string? Header(string name) => Headers.TryGetValue(name, out var v) ? v : null;
}

internal sealed class FaultyHttp : HttpMessageHandler
{
    public Func<HttpRequestMessage, HttpResponseMessage>? Route { get; set; }

    public List<Sent> Requests { get; } = [];

    public static FaultyHttp Streamed(Func<Stream> body, long? length) =>
        new() { Route = _ => StreamedResponse(body(), length) };

    public static HttpResponseMessage StreamedResponse(Stream body, long? length)
    {
        var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(body) };
        response.Content.Headers.ContentLength = length;
        return response;
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Add(new Sent(
            request.RequestUri!.AbsoluteUri,
            request.Headers.ToDictionary(h => h.Key, h => string.Join(",", h.Value), StringComparer.OrdinalIgnoreCase),
            request.Headers.Range?.Ranges.FirstOrDefault()?.From));
        return Task.FromResult(Route?.Invoke(request) ?? new HttpResponseMessage(HttpStatusCode.NotFound));
    }
}

/// <summary>Zero bytes up to <c>total</c>; after <c>stallAfter</c> bytes it sends nothing until cancelled.</summary>
internal sealed class SlowStream(long total, long stallAfter) : Stream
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

/// <summary>A buffered fixture body that simulates an HTTP stream without a known length.</summary>
internal sealed class NonSeekableStream(byte[] bytes) : MemoryStream(bytes)
{
    public override bool CanSeek => false;
}
