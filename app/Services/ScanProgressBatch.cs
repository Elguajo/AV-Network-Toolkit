using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using NetworkProfileManager.Models;

namespace NetworkProfileManager.Services;

/// <summary>
/// AUD-10: collects scanner progress from the worker threads without touching the UI.
/// The scanner reports once per address (up to 65,536 per sweep); posting each report to
/// the dispatcher queued that many UI callbacks. The view model drains this buffer on a
/// short timer and once more when the sweep ends, so the UI updates a few times a second.
/// </summary>
internal sealed class ScanProgressBatch : IProgress<ScanProgress>
{
    private readonly ConcurrentQueue<ScanResult> _online = new();
    private int _current, _total;

    public void Report(ScanProgress value)
    {
        if (value.Result is { IsOnline: true }) _online.Enqueue(value.Result);
        // Workers finish out of order, so keep the highest count seen.
        int seen;
        while ((seen = Volatile.Read(ref _current)) < value.Current
               && Interlocked.CompareExchange(ref _current, value.Current, seen) != seen) { }
        Volatile.Write(ref _total, value.Total);
    }

    /// <summary>Returns the online results reported since the last drain, in report order,
    /// and the latest progress; <c>Changed</c> is false when nothing new arrived.</summary>
    public (List<ScanResult> Online, int Current, int Total, bool Changed) Drain(int shownCurrent)
    {
        var online = new List<ScanResult>();
        while (_online.TryDequeue(out var result)) online.Add(result);
        int current = Volatile.Read(ref _current), total = Volatile.Read(ref _total);
        return (online, current, total, online.Count > 0 || current != shownCurrent);
    }
}
