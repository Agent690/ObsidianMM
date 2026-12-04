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

    public static string PipeName { get; } = "ObsidianMM-" + Convert.ToHexStringLower(
        SHA256.HashData(Encoding.UTF8.GetBytes(Environment.UserDomainName + "\\" + Environment.UserName)))[..16];

    /// <summary>Sends a link to a running instance. Returns false if none answered quickly.</summary>
    public static bool TrySend(string message)
    {
        try
        {
            using var client = new NamedPipeClientStream(".", PipeName, PipeDirection.Out, PipeOptions.CurrentUserOnly);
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
                    await using var server = new NamedPipeServerStream(PipeName, PipeDirection.In, 1, PipeTransmissionMode.Byte,
                        PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                    await server.WaitForConnectionAsync(_stop.Token).ConfigureAwait(false);
                    using var reader = new StreamReader(server, Encoding.UTF8);
                    var buffer = new char[MaxMessageChars];
                    var read = await reader.ReadBlockAsync(buffer.AsMemory(), _stop.Token).ConfigureAwait(false);
                    received(new string(buffer, 0, read));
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
