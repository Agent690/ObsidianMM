namespace ObsidianMM.Desktop.Platform;

/// <summary>
/// BUG-029: the pipe listens from the start of the owner process, before the window exists. Messages that arrive before
/// <see cref="Ready"/> wait here (a few at most, oldest kept) and are delivered once, in order, when the window can show them.
/// </summary>
internal sealed class PendingLinks
{
    public const int MaxWaiting = 8;

    private readonly Lock _gate = new();
    private readonly List<string> _waiting = [];
    private Action<string>? _deliver;

    /// <summary>Called on the pipe's background thread for each message.</summary>
    public void Receive(string message)
    {
        ArgumentNullException.ThrowIfNull(message);
        Action<string>? deliver;
        lock (_gate)
        {
            deliver = _deliver;
            if (deliver is null)
            {
                if (_waiting.Count < MaxWaiting)
                {
                    _waiting.Add(message);
                }

                return;
            }
        }

        deliver(message);
    }

    /// <summary>Delivers what was waiting, then sends later messages straight to <paramref name="deliver"/>. Only the first call counts.</summary>
    public void Ready(Action<string> deliver)
    {
        ArgumentNullException.ThrowIfNull(deliver);
        string[] waiting;
        lock (_gate)
        {
            if (_deliver is not null)
            {
                return;
            }

            _deliver = deliver;
            waiting = [.. _waiting];
            _waiting.Clear();
        }

        foreach (var message in waiting)
        {
            deliver(message);
        }
    }
}
