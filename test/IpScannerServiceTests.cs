using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using NetworkProfileManager.Models;
using NetworkProfileManager.Services;

namespace NetworkProfileManager.Tests;

public class IpScannerServiceTests
{
    [Theory]
    [InlineData("192.0.2.100", "255.255.254.0", "192.0.2.1", "192.0.3.254")]
    [InlineData("192.0.2.220", "255.255.255.128", "192.0.2.129", "192.0.2.254")]
    [InlineData("192.0.2.21", "255.255.255.254", "192.0.2.20", "192.0.2.21")]
    [InlineData("192.0.2.21", "255.255.255.255", "192.0.2.21", "192.0.2.21")]
    public void SubnetSuggestionRespectsPrefix(string ip, string mask, string first, string last)
        => Assert.Equal((first, last), IpScannerService.SuggestRange(ip, mask)!.Value);

    [Theory]
    [InlineData("192.0.2.100", "255.254.0.0")]
    [InlineData("192.0.2.100", "255.0.255.0")]
    [InlineData("192.0.2", "255.255.255.0")]
    [InlineData("0.0.0.0", "255.255.255.0")]
    public void UnknownOrOversizeSubnetHasNoAutomaticSuggestion(string ip, string mask)
        => Assert.Null(IpScannerService.SuggestRange(ip, mask));

    [Theory]
    [InlineData("0.0.0.0", "255.255.255.255")]
    [InlineData("192.0.2", "192.0.2.3")]
    [InlineData("::1", "::1")]
    [InlineData("192.0.2.256", "192.0.2.3")]
    public void InvalidOrOverflowingRangeIsRejectedBeforeProbing(string start, string end)
    {
        var svc = new IpScannerService((_, _, _) => throw new Exception("Unexpected probe"));
        Assert.Throws<ArgumentException>(() => { _ = svc.ScanRangeAsync(start, end); });
    }

    private sealed class InlineProgress(Action<ScanProgress> report) : IProgress<ScanProgress>
    {
        public void Report(ScanProgress value) => report(value);
    }

    [Fact]
    public async Task ScanRangeAsync_RaisesProgress_ForEachAddress()
    {
        var probed = new ConcurrentBag<string>();
        var progress = new ConcurrentBag<ScanProgress>();
        var svc = new IpScannerService((ip, _, _) =>
        {
            probed.Add(ip);
            return new ScanResult { IpAddress = ip, IsOnline = true };
        });
        var results = await svc.ScanRangeAsync("192.0.2.1", "192.0.2.3",
            100, 8, new InlineProgress(progress.Add), CancellationToken.None);

        Assert.Equal(3, probed.Count);
        Assert.Equal(3, progress.Count);
        Assert.All(progress, p => Assert.Equal(3, p.Total));
        Assert.Equal(new[] { "192.0.2.1", "192.0.2.2", "192.0.2.3" },
            results.ConvertAll(r => r.IpAddress));
        Assert.All(results, r => Assert.True(r.IsOnline));
    }

    [Fact]
    public async Task ScanRangeAsync_RespectsCancellation()
    {
        using var cts = new CancellationTokenSource();
        int calls = 0;
        var svc = new IpScannerService((ip, _, _) =>
        {
            Interlocked.Increment(ref calls);
            cts.Cancel();
            return new ScanResult { IpAddress = ip };
        });
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            svc.ScanRangeAsync("192.0.2.1", "192.0.2.100", 100, 1, null, cts.Token));
        Assert.Equal(1, calls);
    }

    [Fact]
    public void ScanRangeAsync_RejectsReversedRangeBeforeProbing()
    {
        var svc = new IpScannerService((_, _, _) => throw new Exception("Unexpected probe"));
        Assert.Throws<ArgumentException>(() => { _ = svc.ScanRangeAsync("192.0.2.3", "192.0.2.1"); });
    }
}
