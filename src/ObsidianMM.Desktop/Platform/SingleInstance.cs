using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace ObsidianMM.Desktop.Platform;

/// <summary>
/// Hands an nxm:// link from a second ObsidianMM process to the one already running, over a named pipe that only the
/// current Windows user can open. The receiver treats the text as untrusted and parses it strictly.
/// </summary>
public sealed partial class SingleInstance : IDisposable
{
    private const int MaxMessageChars = 4096;
    private readonly CancellationTokenSource _stop = new();
    private readonly string _pipeName;
    private readonly TimeSpan _readLimit;

    public SingleInstance()
        : this(PipeName, TimeSpan.FromSeconds(2))
    {
    }

    /// <summary>For tests: a private pipe name, and how long one sender may take to send its message.</summary>
    internal SingleInstance(string pipeName, TimeSpan readLimit)
    {
        _pipeName = pipeName;
        _readLimit = readLimit;
    }

    public static string PipeName { get; } = "ObsidianMM-" + Convert.ToHexStringLower(
        SHA256.HashData(Encoding.UTF8.GetBytes(Environment.UserDomainName + "\\" + Environment.UserName)))[..16];

    /// <summary>Sends a link to a running instance. Returns false if none answered quickly.</summary>
    public static bool TrySend(string message) => TrySend(PipeName, message);

    internal static bool TrySend(string pipeName, string message)
    {
        try
        {
            using var client = new NamedPipeClientStream(".", pipeName, PipeDirection.Out, PipeOptions.CurrentUserOnly);
            client.Connect(500);
            using var writer = new StreamWriter(client, Encoding.UTF8);
            writer.Write(message.Length > MaxMessageChars ? message[..MaxMessageChars] : message);
            writer.Flush();
            return true;
        }
        catch (Exception ex) when (ex is TimeoutException or IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Starts listening; <paramref name="received"/> is called on a background thread for each message.</summary>
    public void Listen(Action<string> received)
    {
        ArgumentNullException.ThrowIfNull(received);
        _ = Task.Run(async () =>
        {
            while (!_stop.IsCancellationRequested)
            {
                try
                {
                    await using var server = new NamedPipeServerStream(_pipeName, PipeDirection.In, 1, PipeTransmissionMode.Byte,
                        PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                    await server.WaitForConnectionAsync(_stop.Token).ConfigureAwait(false);

                    // One sender gets a short time to send and close (BUG-041). The pipe takes one connection at a time,
                    // so a sender that never finishes would otherwise block every later link until ObsidianMM restarts.
                    using var limit = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
                    limit.CancelAfter(_readLimit);
                    using var reader = new StreamReader(server, Encoding.UTF8);
                    var buffer = new char[MaxMessageChars];
                    var read = await reader.ReadBlockAsync(buffer.AsMemory(), limit.Token).ConfigureAwait(false);
                    received(new string(buffer, 0, read));
                }
                catch (OperationCanceledException) when (!_stop.IsCancellationRequested)
                {
                    // Too slow: drop this sender and whatever it sent, and wait for the next one.
                }
                catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException)
                {
                    return;
                }
                catch (IOException)
                {
                    // Another instance owns the pipe or a client vanished; try again shortly.
                    await Task.Delay(500).ConfigureAwait(false);
                }
            }
        });
    }

    /// <summary>
    /// Lets the open window take the foreground when a second launch hands over to it. Windows only allows that when the
    /// process the user just started (this one) grants it.
    /// </summary>
    public static void AllowOpenWindowToComeForward() => _ = AllowSetForegroundWindow(AnyProcess);

    private const int AnyProcess = -1;

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AllowSetForegroundWindow(int processId);

    public void Dispose()
    {
        _stop.Cancel();
        _stop.Dispose();
    }
}
