using System.IO;
using System.IO.Pipes;
using System.Text;

namespace TaskDash.UI.Services;

/// <summary>
/// Enforces a single TaskDash instance per Windows user session via a named Mutex.
/// Secondary launches signal the primary instance over a local named pipe to restore from tray;
/// if signaling fails, callers can fall back to a friendly "already running" dialog.
/// </summary>
public sealed class SingleInstanceGuard : IDisposable
{
#if DEBUG
    private const string MutexName = @"Local\TaskDash.SingleInstance.Mutex.v1.Debug";
    private const string PipeName = "TaskDash.SingleInstance.Pipe.v1.Debug";
#else
    private const string MutexName = @"Local\TaskDash.SingleInstance.Mutex.v1";
    private const string PipeName = "TaskDash.SingleInstance.Pipe.v1";
#endif

    private Mutex? _mutex;
    private CancellationTokenSource? _cts;
    private bool _ownsMutex;

    public bool IsPrimaryInstance => _ownsMutex;

    public bool TryAcquire()
    {
        _mutex = new Mutex(initiallyOwned: true, name: MutexName, out _ownsMutex);
        return _ownsMutex;
    }

    /// <summary>
    /// Attempts to notify the running primary instance to restore its window.
    /// Returns true if the primary instance acknowledged.
    /// </summary>
    public static bool TrySignalPrimaryToRestore(int timeoutMs = 1200)
    {
        try
        {
            using var client = new NamedPipeClientStream(".", PipeName, PipeDirection.Out);
            client.Connect(timeoutMs);
            var bytes = Encoding.UTF8.GetBytes("ACTIVATE\n");
            client.Write(bytes, 0, bytes.Length);
            client.Flush();
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Starts listening for secondary-instance activation requests on a background thread.
    /// </summary>
    public void StartActivationListener(Action onActivateRequested)
    {
        if (!_ownsMutex) return;
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;

        _ = Task.Run(async () =>
        {
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    await using var server = new NamedPipeServerStream(
                        PipeName,
                        PipeDirection.In,
                        1,
                        PipeTransmissionMode.Byte,
                        PipeOptions.Asynchronous);

                    await server.WaitForConnectionAsync(ct);
                    using var reader = new StreamReader(server, Encoding.UTF8, leaveOpen: true);
                    var line = await reader.ReadLineAsync(ct);
                    if (string.Equals(line?.Trim(), "ACTIVATE", StringComparison.OrdinalIgnoreCase))
                    {
                        onActivateRequested();
                    }
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch
                {
                    await Task.Delay(250, ct);
                }
            }
        }, ct);
    }

    public void Dispose()
    {
        try { _cts?.Cancel(); } catch { }
        try { _cts?.Dispose(); } catch { }
        if (_ownsMutex && _mutex != null)
        {
            try { _mutex.ReleaseMutex(); } catch { }
            _ownsMutex = false;
        }
        try { _mutex?.Dispose(); } catch { }
    }
}
