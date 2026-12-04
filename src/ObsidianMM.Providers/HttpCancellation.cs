namespace ObsidianMM.Providers;

internal static class HttpCancellation
{
    public static bool IsUserCancel(OperationCanceledException exception, CancellationToken ownToken) =>
        ownToken.IsCancellationRequested && exception.InnerException is not TimeoutException;
}
