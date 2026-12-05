using System;
using System.Buffers.Binary;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace NetworkProfileManager.Services;

// Owns a PowerShell process that only accepts the fixed observation protocol.
internal sealed class WindowsApplyObservationProcess(string script, TimeSpan? queryTimeout = null) : IDisposable
{
    private static readonly UTF8Encoding Utf8 = new(false, true);
    private readonly SemaphoreSlim _requests = new(1, 1);
    private readonly object _processLock = new();
    private Process? _process;
    private bool _snapshotRead;
    private bool _disposed;

    internal async Task<string?> QueryAsync(string request, bool snapshot, bool warmUp, CancellationToken cancellation)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        timeout.CancelAfter(queryTimeout ?? TimeSpan.FromSeconds(20));
        try
        {
            await _requests.WaitAsync(timeout.Token).ConfigureAwait(false);
            try
            {
                var process = GetProcess(timeout.Token);
                if (warmUp && _snapshotRead) return null;
                // Redirected Windows pipes can be backed by synchronous handles. Terminate the
                // child even when a pending read does not honor the cancellation token itself.
                using var abort = timeout.Token.UnsafeRegister(static child => TryKill((Process)child!), process);

                await process.StandardInput.WriteLineAsync(request.AsMemory(), timeout.Token).ConfigureAwait(false);
                await process.StandardInput.FlushAsync(timeout.Token).ConfigureAwait(false);
                var output = process.StandardOutput.BaseStream;
                var header = new byte[sizeof(int)];
                await output.ReadExactlyAsync(header, timeout.Token).ConfigureAwait(false);
                var size = BinaryPrimitives.ReadInt32LittleEndian(header);
                if (size <= 0 || size > ProjectApplyWire.MaxBytes) throw new ApplyObservationException();
                var payload = new byte[size];
                await output.ReadExactlyAsync(payload, timeout.Token).ConfigureAwait(false);
                var result = Utf8.GetString(payload);
                timeout.Token.ThrowIfCancellationRequested();
                _snapshotRead |= snapshot;
                return result;
            }
            catch
            {
                // There may still be a reply in the old pipe after any failed exchange.
                AbortProcess();
                throw;
            }
            finally { _requests.Release(); }
        }
        catch (Exception) when (cancellation.IsCancellationRequested) { throw new OperationCanceledException(cancellation); }
        catch (Exception) { throw new ApplyObservationException(); }
    }

    private Process GetProcess(CancellationToken cancellation)
    {
        lock (_processLock)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            cancellation.ThrowIfCancellationRequested();
            if (_process is { HasExited: false }) return _process;
            StopProcess();
            var directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "WindowsPowerShell", "v1.0");
            var start = new ProcessStartInfo(Path.Combine(directory, "powershell.exe"))
            {
                WorkingDirectory = directory,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            // The elevated child must not resolve modules from a user-writable search path.
            start.Environment["PSModulePath"] = Path.Combine(directory, "Modules");
            foreach (var argument in new[] { "-NoLogo", "-NoProfile", "-NonInteractive", "-EncodedCommand",
                Convert.ToBase64String(Encoding.Unicode.GetBytes(script)) }) start.ArgumentList.Add(argument);
            _process = Process.Start(start) ?? throw new ApplyObservationException();
            _ = DrainErrorAsync(_process.StandardError.BaseStream);
            return _process;
        }
    }

    private static async Task DrainErrorAsync(Stream error)
    {
        try { await error.CopyToAsync(Stream.Null).ConfigureAwait(false); }
        catch (IOException) { }
        catch (ObjectDisposedException) { }
    }

    private void StopProcess()
    {
        _snapshotRead = false;
        var process = _process;
        _process = null;
        if (process == null) return;
        TryKill(process);
        // Process.Dispose does not close its redirected streams after they have been accessed.
        // Close stdin even if termination failed, so an idle helper sees end of input.
        try { process.StandardInput.Dispose(); }
        catch (IOException) { }
        process.StandardOutput.Dispose();
        process.StandardError.Dispose();
        process.Dispose();
    }

    private static void TryKill(Process process)
    {
        try
        {
            try { process.Kill(entireProcessTree: true); }
            catch (AggregateException) { process.Kill(); }
        }
        catch (InvalidOperationException) { }
        catch (System.ComponentModel.Win32Exception) { }
    }

    private void AbortProcess()
    {
        lock (_processLock) StopProcess();
    }

    public void Dispose()
    {
        lock (_processLock)
        {
            _disposed = true;
            StopProcess();
        }
    }
}
