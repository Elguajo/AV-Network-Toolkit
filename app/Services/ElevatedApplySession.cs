using System;
using System.ComponentModel;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using NetworkProfileManager.Models;

namespace NetworkProfileManager.Services;

// One connected elevated worker and the pipe that is its only command channel.
internal interface IElevatedWorkerChannel : IDisposable
{
    Stream Pipe { get; }
    bool IsAlive { get; }
    Task ConnectAsync(CancellationToken cancellation);
    // Closing the pipe removes permission for the next command; true once the worker has exited.
    Task<bool> CloseAndWaitAsync(TimeSpan grace);
}

// ADR-077: keep the elevated worker for the application session, so only the first
// apply after start shows UAC. Every request remains a separate confirmed, expiring
// ProjectApplyRequest that the worker validates again; any doubt discards the worker.
internal sealed class ElevatedApplySession
{
    internal static readonly ElevatedApplySession Shared = new(ProjectApplyElevation.StartWorker, NetworkMutationLease.Inhibit);

    private readonly Func<IElevatedWorkerChannel> _start;
    private readonly Action _inhibit;
    private readonly TimeSpan _requestLimit;
    private readonly TimeSpan _grace;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private IElevatedWorkerChannel? _channel;
    private bool _closed;

    internal ElevatedApplySession(Func<IElevatedWorkerChannel> start, Action inhibit,
        TimeSpan? requestLimit = null, TimeSpan? grace = null)
    {
        _start = start;
        _inhibit = inhibit;
        _requestLimit = requestLimit ?? TimeSpan.FromMinutes(3);
        _grace = grace ?? TimeSpan.FromSeconds(45);
    }

    internal bool HasWorker => _channel?.IsAlive == true;

    internal async Task<ApplyExecutionResult> ExecuteAsync(ProjectApplyRequest request, CancellationToken cancellation)
    {
        await _gate.WaitAsync();
        try
        {
            if (_closed) throw new IOException("Elevation unavailable.");
            // A worker that ended while idle received no request, so a new one may start.
            if (_channel != null && !_channel.IsAlive) { _channel.Dispose(); _channel = null; }
            var fresh = _channel == null;
            if (fresh)
            {
                cancellation.ThrowIfCancellationRequested();
                try { _channel = await Task.Run(_start); }
                catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
                { return new(ApplyExecutionStatus.ElevationDenied, false, "UacDenied"); }
            }
            var channel = _channel!;
            using var timeout = new CancellationTokenSource(_requestLimit);
            try
            {
                if (fresh) await channel.ConnectAsync(timeout.Token);
                await ProjectApplyWire.WriteAsync(channel.Pipe, request, timeout.Token);
                while (true)
                {
                    var message = await ProjectApplyWire.ReadAsync<ApplyWorkerMessage>(channel.Pipe, timeout.Token);
                    if (message.Kind == "result" && message.Result != null)
                    {
                        if (!ProjectApplyElevation.ValidResult(message.Result)) throw new IOException("Worker rejected.");
                        return message.Result;
                    }
                    if (message.Kind != "ready" || message.Stage is not ("Address" or "DnsPrimary" or "DnsSecondary"))
                        throw new IOException("Protocol rejected.");
                    await ProjectApplyWire.WriteAsync(channel.Pipe, !cancellation.IsCancellationRequested, timeout.Token);
                }
            }
            catch
            {
                // Wait for an in-flight bounded command before the caller reads actual state.
                _channel = null;
                bool exited;
                try { exited = await channel.CloseAndWaitAsync(_grace); }
                finally { channel.Dispose(); }
                if (!exited)
                {
                    _inhibit();
                    return new(ApplyExecutionStatus.Unknown, true, "WorkerStillRunning");
                }
                return new(ApplyExecutionStatus.Unknown, true, "WorkerTransport");
            }
        }
        finally { _gate.Release(); }
    }

    // Application exit: close an idle worker's pipe so it exits; never interrupt an active apply.
    internal void Close()
    {
        if (!_gate.Wait(0)) return;
        try
        {
            _closed = true;
            _channel?.Dispose();
            _channel = null;
        }
        finally { _gate.Release(); }
    }
}
