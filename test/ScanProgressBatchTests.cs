using NetworkProfileManager.Models;
using NetworkProfileManager.Services;

namespace NetworkProfileManager.Tests;

// AUD-10: scanner progress is buffered off the UI thread and drained in batches.
public class ScanProgressBatchTests
{
    private static ScanProgress At(int current, int total, string? online = null, bool isOnline = true)
        => new() { Current = current, Total = total, Result = online == null ? null : new ScanResult { IpAddress = online, IsOnline = isOnline } };

    [Fact]
    public void DrainReturnsOnlineResultsInReportOrderAndTheHighestCount()
    {
        var batch = new ScanProgressBatch();
        batch.Report(At(2, 10, "192.0.2.2"));
        batch.Report(At(1, 10, "192.0.2.1", isOnline: false));
        batch.Report(At(3, 10, "192.0.2.3"));
        var (online, current, total, changed) = batch.Drain(-1);
        Assert.Equal(new[] { "192.0.2.2", "192.0.2.3" }, online.Select(r => r.IpAddress));
        Assert.Equal(3, current); Assert.Equal(10, total); Assert.True(changed);
    }

    [Fact]
    public void SecondDrainWithoutNewReportsChangesNothing()
    {
        var batch = new ScanProgressBatch();
        batch.Report(At(1, 4, "192.0.2.1"));
        var first = batch.Drain(-1);
        var second = batch.Drain(first.Current);
        Assert.Empty(second.Online); Assert.False(second.Changed);
        batch.Report(At(2, 4));
        Assert.True(batch.Drain(first.Current).Changed); // a count change alone is shown
    }

    [Fact]
    public async Task ParallelWorkersLoseNoResultAndEndAtTheTotal()
    {
        const int total = 65536; // the largest sweep the scanner allows
        Assert.Equal((uint)total, IpScannerService.MaxHosts);
        var batch = new ScanProgressBatch();
        var collected = new List<ScanResult>();
        int counter = 0;
        var workers = Enumerable.Range(0, 32).Select(_ => Task.Run(() =>
        {
            int c;
            while ((c = Interlocked.Increment(ref counter)) <= total)
                batch.Report(At(c, total, $"10.0.{c / 256}.{c % 256}", isOnline: c % 7 == 0));
        })).ToArray();
        int drains = 0;
        while (!workers.All(w => w.IsCompleted)) { collected.AddRange(batch.Drain(-1).Online); drains++; await Task.Delay(1); }
        await Task.WhenAll(workers);
        var last = batch.Drain(-1);
        collected.AddRange(last.Online);
        Assert.Equal(total / 7, collected.Count);
        Assert.Equal(collected.Count, collected.Select(r => r.IpAddress).Distinct().Count());
        Assert.Equal(total, last.Current); Assert.Equal(total, last.Total);
        Assert.True(drains < total / 10, $"{drains} drains for {total} reports"); // batched, not one UI update per address
    }
}
