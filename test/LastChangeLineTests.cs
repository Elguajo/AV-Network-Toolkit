using System.Collections.ObjectModel;
using NetworkProfileManager.Helpers;
using NetworkProfileManager.Models;
using NetworkProfileManager.ViewModels;

namespace NetworkProfileManager.Tests;

// ADR-085 / UI-PROFILE-PAGE-02: the "Last change" line shows the newest history entry.
public class LastChangeLineTests
{
    private static readonly DateTime At = new(2026, 12, 7, 14, 2, 0);

    private static AdapterViewModel Adapter(params HistoryEntry[] history)
        => new(new AdapterInfo { Id = Guid.NewGuid().ToString(), Name = "Ethernet" }, new ObservableCollection<HistoryEntry>(history));

    [Fact]
    public void NoHistoryHidesTheLine()
    {
        var adapter = Adapter();
        Assert.False(adapter.HasHistory); Assert.Null(adapter.LastChange); Assert.Equal("", adapter.LastChangeText);
        Assert.Equal(Loc.Format("History.Open", 0), adapter.HistoryButtonText);
    }

    [Fact]
    public void NewestEntryIsShownWithItsProfile()
    {
        var newest = new HistoryEntry { Timestamp = At, OldIp = "203.0.113.100", NewIp = "192.0.2.50", ProfileName = "Crestron Control" };
        var adapter = Adapter(newest, new HistoryEntry { Timestamp = At.AddDays(-1), OldIp = "198.51.100.1", NewIp = "DHCP" });
        Assert.True(adapter.HasHistory); Assert.Same(newest, adapter.LastChange);
        Assert.Equal(Loc.Format("History.LastChangeProfile", At, "203.0.113.100", "192.0.2.50", "Crestron Control"), adapter.LastChangeText);
        Assert.Equal(Loc.Format("History.Open", 2), adapter.HistoryButtonText);
    }

    [Fact]
    public void DhcpOriginAndMissingProfileAreReadable()
    {
        var adapter = Adapter(new HistoryEntry { Timestamp = At, OldIp = "", WasDhcp = true, NewIp = "192.0.2.50" });
        Assert.Equal(Loc.Format("History.LastChange", At, "DHCP", "192.0.2.50"), adapter.LastChangeText);
        var unknown = Adapter(new HistoryEntry { Timestamp = At, OldIp = "", NewIp = "" });
        Assert.Equal(Loc.Format("History.LastChange", At, "—", "—"), unknown.LastChangeText);
    }

    [Fact]
    public void LineFollowsInsertAndClear()
    {
        var adapter = Adapter();
        var raised = new List<string?>();
        adapter.PropertyChanged += (_, e) => raised.Add(e.PropertyName);
        var entry = new HistoryEntry { Timestamp = At, OldIp = "192.0.2.1", NewIp = "192.0.2.2" };
        adapter.History.Insert(0, entry);
        Assert.Same(entry, adapter.LastChange); Assert.True(adapter.HasHistory);
        Assert.Contains(nameof(AdapterViewModel.LastChange), raised); Assert.Contains(nameof(AdapterViewModel.HasHistory), raised);
        Assert.Contains(nameof(AdapterViewModel.LastChangeText), raised); Assert.Contains(nameof(AdapterViewModel.HistoryButtonText), raised);
        adapter.History.Clear();
        Assert.False(adapter.HasHistory); Assert.Equal("", adapter.LastChangeText);
    }
}
