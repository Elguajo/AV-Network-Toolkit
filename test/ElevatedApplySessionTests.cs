using System.ComponentModel;
using System.IO;
using System.IO.Pipes;
using NetworkProfileManager.Models;
using NetworkProfileManager.Services;

namespace NetworkProfileManager.Tests;

// ADR-077: one elevated worker per application session. The "worker" here is the real
// ServeAsync loop on an in-process named pipe; no UAC, netsh or network access.
public sealed class ElevatedApplySessionTests
{
    private static readonly ApplyExecutionResult Done = new(ApplyExecutionStatus.Finished, true, "CommandsFinished");
    private static ProjectApplyRequest Request() => new(1, Guid.NewGuid(), DateTimeOffset.UtcNow.AddMinutes(2),
        ProjectApplyTests.Snapshot(), ProjectApplyTests.Intent());

    // The worker's end of the pipe. Counts reads so a test can wait until the worker is
    // really idle (waiting for the next request) before simulating that it ended.
    private sealed class ObservedStream(Stream inner) : Stream
    {
        private int _started, _finished;
        internal bool ReadPending => Volatile.Read(ref _started) > Volatile.Read(ref _finished);
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref _started);
            try { return await inner.ReadAsync(buffer, cancellationToken); }
            finally { Interlocked.Increment(ref _finished); }
        }
        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
            => ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
            => inner.WriteAsync(buffer, cancellationToken);
        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
            => inner.WriteAsync(buffer, offset, count, cancellationToken);
        public override Task FlushAsync(CancellationToken cancellationToken) => inner.FlushAsync(cancellationToken);
        public override bool CanRead => inner.CanRead;
        public override bool CanSeek => false;
        public override bool CanWrite => inner.CanWrite;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() => inner.Flush();
        public override int Read(byte[] buffer, int offset, int count) => inner.Read(buffer, offset, count);
        public override void Write(byte[] buffer, int offset, int count) => inner.Write(buffer, offset, count);
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        protected override void Dispose(bool disposing) { if (disposing) inner.Dispose(); base.Dispose(disposing); }
    }

    private sealed class Worker : IElevatedWorkerChannel
    {
        private readonly NamedPipeServerStream _server;
        private readonly NamedPipeClientStream _client;
        private ObservedStream? _observed;
        internal readonly TaskCompletionSource ParentExit = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal readonly List<Guid> Requests = new();
        internal readonly List<bool> Boundaries = new();
        internal Func<ProjectApplyRequest, ApplyExecutionResult> Result = _ => Done;
        internal bool IgnoreClose;
        internal Task<int>? Serving;

        internal Worker()
        {
            var name = "AVNetworkToolkit_Test_" + Guid.NewGuid().ToString("N");
            _server = new NamedPipeServerStream(name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
            _client = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.Asynchronous);
        }
        public Stream Pipe => _server;
        public bool IsAlive => Serving is { IsCompleted: false };
        public async Task ConnectAsync(CancellationToken cancellation)
        {
            var wait = _server.WaitForConnectionAsync(cancellation);
            await _client.ConnectAsync(cancellation);
            await wait;
            _observed = new ObservedStream(_client);
            Serving = Task.Run(() => ProjectApplyElevation.ServeAsync(_observed, async (request, boundary) =>
            {
                Requests.Add(request.OperationId);
                Boundaries.Add(await boundary("Address"));
                return Result(request);
            }, ParentExit.Task, TimeSpan.FromSeconds(10)));
        }
        public async Task<bool> CloseAndWaitAsync(TimeSpan grace)
        {
            _server.Dispose();
            if (IgnoreClose || Serving == null) return !IgnoreClose;
            try { await Serving.WaitAsync(grace); } catch { }
            return Serving.IsCompleted;
        }
        // Simulates the elevated process ending while idle. The session returns as soon as it
        // has read the result, while the worker may still be flushing it; a real process ends
        // on its own, so wait until the worker is waiting for the next request (CI run
        // 47504986666 disposed the pipe mid-flush: ObjectDisposedException in WriteAsync).
        internal async Task<int> EndIdle()
        {
            await WaitIdleAsync();
            _client.Dispose();
            return await Serving!;
        }
        internal async Task WaitIdleAsync()
        {
            var deadline = DateTime.UtcNow.AddSeconds(10);
            while (_observed is not { ReadPending: true } && !Serving!.IsCompleted)
            {
                if (DateTime.UtcNow > deadline) throw new TimeoutException("Worker never became idle.");
                await Task.Delay(5);
            }
        }
        internal Task RawWriteAsync(byte[] frame) => _server.WriteAsync(frame).AsTask();
        // The application can close only its own end; the worker's end belongs to the
        // elevated process and closes when that process ends (CI run 47860146085 disposed
        // it mid-flush: ObjectDisposedException in WriteAsync).
        public void Dispose()
        {
            _server.Dispose();
            if (IgnoreClose) return;
            if (Serving == null) _client.Dispose();
            else Serving.ContinueWith(_ => _client.Dispose(), TaskScheduler.Default);
        }
    }

    private sealed class Host
    {
        internal readonly List<Worker> Started = new();
        internal int Inhibits, Denials;
        internal readonly ElevatedApplySession Session;
        internal Action<Worker>? Configure;
        internal Host() => Session = new(() =>
        {
            if (Denials > 0) { Denials--; throw new Win32Exception(1223); }
            var worker = new Worker(); Configure?.Invoke(worker); Started.Add(worker); return worker;
        }, () => Inhibits++, TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(2));
    }

    [Fact]
    public async Task ConsecutiveAppliesReuseOneElevatedWorker()
    {
        var host = new Host();
        var first = Request(); var second = Request(); var third = Request();
        Assert.Equal(Done, await host.Session.ExecuteAsync(first, default));
        Assert.Equal(Done, await host.Session.ExecuteAsync(second, default));
        Assert.Equal(Done, await host.Session.ExecuteAsync(third, default));
        var worker = Assert.Single(host.Started); // one UAC prompt for the session
        Assert.Equal(new[] { first.OperationId, second.OperationId, third.OperationId }, worker.Requests);
        Assert.Equal(new[] { true, true, true }, worker.Boundaries);
        Assert.True(host.Session.HasWorker); Assert.Equal(0, host.Inhibits);
    }

    [Fact]
    public async Task UacRefusalIsKnownNoChangeAndTheNextApplyAsksAgain()
    {
        var host = new Host { Denials = 1 };
        var refused = await host.Session.ExecuteAsync(Request(), default);
        Assert.Equal(ApplyExecutionStatus.ElevationDenied, refused.Status); Assert.Equal("UacDenied", refused.Stage);
        Assert.False(refused.MayHaveChanged); Assert.Empty(host.Started); Assert.False(host.Session.HasWorker);
        Assert.Equal(Done, await host.Session.ExecuteAsync(Request(), default));
        Assert.Single(host.Started);
    }

    [Fact]
    public async Task WorkerThatEndedWhileIdleIsReplacedWithoutAnUnknownResult()
    {
        var host = new Host();
        await host.Session.ExecuteAsync(Request(), default);
        Assert.Equal(0, await host.Started[0].EndIdle());
        Assert.False(host.Session.HasWorker);
        Assert.Equal(Done, await host.Session.ExecuteAsync(Request(), default));
        Assert.Equal(2, host.Started.Count); Assert.Single(host.Started[1].Requests);
    }

    [Fact]
    public async Task InvalidWorkerResultDiscardsTheWorkerAndNeverReportsSuccess()
    {
        var host = new Host { Configure = w => w.Result = _ => new(ApplyExecutionStatus.Finished, false, "Address") };
        var result = await host.Session.ExecuteAsync(Request(), default);
        Assert.Equal(ApplyExecutionStatus.Unknown, result.Status); Assert.Equal("WorkerTransport", result.Stage);
        Assert.True(result.MayHaveChanged); Assert.False(host.Session.HasWorker);
        Assert.True(host.Started[0].Serving!.IsCompleted); // closing the pipe ended the worker
        host.Configure = null;
        Assert.Equal(Done, await host.Session.ExecuteAsync(Request(), default));
        Assert.Equal(2, host.Started.Count);
    }

    [Fact]
    public async Task WorkerThatDoesNotExitAfterFailureInhibitsFurtherMutation()
    {
        var host = new Host { Configure = w => { w.IgnoreClose = true; w.Result = _ => new(ApplyExecutionStatus.Finished, false, "Address"); } };
        var result = await host.Session.ExecuteAsync(Request(), default);
        Assert.Equal("WorkerStillRunning", result.Stage); Assert.Equal(ApplyExecutionStatus.Unknown, result.Status);
        Assert.Equal(1, host.Inhibits);
    }

    [Fact]
    public async Task CancelledRequestOnReusedWorkerWithholdsCommandPermission()
    {
        var host = new Host { Configure = w => w.Result = r => w.Boundaries[^1] ? Done : new(ApplyExecutionStatus.Cancelled, false, "Address") };
        await host.Session.ExecuteAsync(Request(), default);
        using var cancelled = new CancellationTokenSource(); cancelled.Cancel();
        var result = await host.Session.ExecuteAsync(Request(), cancelled.Token);
        Assert.Equal(ApplyExecutionStatus.Cancelled, result.Status);
        Assert.Equal(new[] { true, false }, host.Started.Single().Boundaries);
        // A cancelled request never starts a new elevated worker.
        var fresh = new Host();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => fresh.Session.ExecuteAsync(Request(), cancelled.Token));
        Assert.Empty(fresh.Started);
    }

    [Fact]
    public async Task WorkerEndsWhenTheApplicationExitsOrClosesTheSession()
    {
        var host = new Host();
        await host.Session.ExecuteAsync(Request(), default);
        var worker = host.Started[0];
        await worker.WaitIdleAsync(); // an idle worker, not one still flushing its last result
        worker.ParentExit.SetResult();
        Assert.Equal(0, await worker.Serving!.WaitAsync(TimeSpan.FromSeconds(5)));

        var closing = new Host();
        await closing.Session.ExecuteAsync(Request(), default);
        await closing.Started[0].WaitIdleAsync();
        closing.Session.Close();
        Assert.Equal(0, await closing.Started[0].Serving!.WaitAsync(TimeSpan.FromSeconds(5)));
        await Assert.ThrowsAsync<IOException>(() => closing.Session.ExecuteAsync(Request(), default));
        Assert.Single(closing.Started);
    }

    [Fact]
    public async Task MalformedFrameStopsTheWorkerInsteadOfBeingIgnored()
    {
        var host = new Host();
        await host.Session.ExecuteAsync(Request(), default);
        var worker = host.Started[0];
        var body = System.Text.Encoding.UTF8.GetBytes("{\"Version\":1,\"Version\":1}");
        await worker.RawWriteAsync(BitConverter.GetBytes(body.Length).Concat(body).ToArray());
        await Assert.ThrowsAnyAsync<Exception>(() => worker.Serving!.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.Single(worker.Requests);
    }
}
