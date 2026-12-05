using System.Diagnostics;
using System.Text.Json;
using NetworkProfileManager.Services;

namespace NetworkProfileManager.Tests;

public sealed class ApplyObservationProcessTests
{
    private const string Snapshot = """
        if ($idx -eq 2) { throw 'Unavailable adapter' }
        if ($idx -eq 3) { return ('a' * 262145) }
        $script:reads++
        @{ Process = $PID; Reads = $script:reads; Index = $idx } | ConvertTo-Json -Compress
        """;

    private static WindowsApplyObservationProcess Create(string snapshot = Snapshot, TimeSpan? timeout = null) =>
        new(WindowsProjectApplyObservation.CreateReaderScript("'[]'", snapshot), timeout);

    private static async Task<(int Process, int Reads, int Index)> Read(WindowsApplyObservationProcess session,
        int index = 12, CancellationToken cancellation = default)
    {
        using var json = JsonDocument.Parse((await session.QueryAsync($"snapshot {index}", true, false, cancellation))!);
        return (json.RootElement.GetProperty("Process").GetInt32(),
            json.RootElement.GetProperty("Reads").GetInt32(), json.RootElement.GetProperty("Index").GetInt32());
    }

    [Fact]
    public async Task WarmUpRunsOncePerProcessAndEveryOrdinaryReadExecutesTheSnapshotAgain()
    {
        using var session = Create();
        Assert.Equal("[]", await session.QueryAsync("adapters", false, false, default));
        Assert.NotNull(await session.QueryAsync("snapshot 12", true, true, default));
        Assert.Null(await session.QueryAsync("snapshot 13", true, true, default));
        var first = await Read(session, 12);
        var second = await Read(session, 13);
        Assert.Equal((first.Process, 2, 12), first);
        Assert.Equal((first.Process, 3, 13), second);
    }

    [Theory]
    [InlineData("snapshot 2")]
    [InlineData("snapshot 3")]
    [InlineData("snapshot 12; throw 'Invalid input'")]
    public async Task FailureClosesTheExchangeAndNextReadUsesACleanReader(string request)
    {
        using var session = Create();
        Assert.Equal(1, (await Read(session)).Reads);
        await Assert.ThrowsAsync<ApplyObservationException>(() => session.QueryAsync(request, true, false, default));
        Assert.Equal(1, (await Read(session)).Reads);
    }

    [Fact]
    public async Task CancellationDuringReadStopsChildAndDiscardsLateReply()
    {
        var signal = "AVNetworkToolkitObservationTest_" + Guid.NewGuid().ToString("N");
        using var entered = new EventWaitHandle(false, EventResetMode.ManualReset, signal);
        using var session = Create($$"""
            if ($idx -eq 4) {
                $event = [Threading.EventWaitHandle]::OpenExisting('{{signal}}')
                try { $null = $event.Set(); [Threading.Thread]::Sleep(30000) }
                finally { $event.Dispose() }
            }
            {{Snapshot}}
            """);
        using var previousChild = Process.GetProcessById((await Read(session)).Process);
        using var cancellation = new CancellationTokenSource();
        var pending = Read(session, 4, cancellation.Token);
        Assert.True(await Task.Run(() => entered.WaitOne(TimeSpan.FromSeconds(5))));
        await cancellation.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending.WaitAsync(TimeSpan.FromSeconds(5)));
        await previousChild.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(1, (await Read(session)).Reads);
    }

    [Fact]
    public async Task CancellingAQueuedReadLeavesTheCurrentExchangeRunning()
    {
        var prefix = "AVNetworkToolkitObservationTest_" + Guid.NewGuid().ToString("N");
        using var entered = new EventWaitHandle(false, EventResetMode.ManualReset, prefix + "_entered");
        using var release = new EventWaitHandle(false, EventResetMode.ManualReset, prefix + "_release");
        using var session = Create($$"""
            if ($idx -eq 4) {
                $entered = [Threading.EventWaitHandle]::OpenExisting('{{prefix}}_entered')
                $release = [Threading.EventWaitHandle]::OpenExisting('{{prefix}}_release')
                try { $null = $entered.Set(); if (-not $release.WaitOne(10000)) { throw 'Test timed out' } }
                finally { $entered.Dispose(); $release.Dispose() }
            }
            {{Snapshot}}
            """);
        var first = await Read(session);
        var running = Read(session, 4);
        Assert.True(await Task.Run(() => entered.WaitOne(TimeSpan.FromSeconds(5))));
        using var cancellation = new CancellationTokenSource();
        var queued = Read(session, 5, cancellation.Token);
        await cancellation.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => queued.WaitAsync(TimeSpan.FromSeconds(5)));
        release.Set();
        Assert.Equal((first.Process, 2, 4), await running.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.Equal((first.Process, 3, 12), await Read(session));
    }

    [Fact]
    public async Task TimeoutStopsChildAndReportsAnObservationFailure()
    {
        using var session = Create("""
            if ($idx -eq 4) { [Threading.Thread]::Sleep(30000) }
            """ + "\n" + Snapshot, TimeSpan.FromSeconds(4));
        using var previousChild = Process.GetProcessById((await Read(session)).Process);
        await Assert.ThrowsAsync<ApplyObservationException>(() => Read(session, 4).WaitAsync(TimeSpan.FromSeconds(10)));
        await previousChild.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(1, (await Read(session)).Reads);
    }

    [Fact]
    public async Task DisposingSessionStopsChildAndPreventsReuse()
    {
        using var session = Create();
        using var child = Process.GetProcessById((await Read(session)).Process);
        session.Dispose();
        await child.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(5));
        await Assert.ThrowsAsync<ApplyObservationException>(() => Read(session));
    }
}
