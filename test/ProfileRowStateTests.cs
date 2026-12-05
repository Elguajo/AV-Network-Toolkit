using System.Collections.ObjectModel;
using System.Globalization;
using NetworkProfileManager.Converters;
using NetworkProfileManager.Models;
using NetworkProfileManager.Services;
using NetworkProfileManager.ViewModels;

namespace NetworkProfileManager.Tests;

/// <summary>
/// ADR-081: every profile row is a project profile. "Selected" must describe the adapter exactly,
/// and Ctrl+N applies a profile by its position in the project, so the label must follow the list.
/// Profiles are built through ProjectProfileConversion so the old local semantics stay covered.
/// </summary>
public class ProfileRowStateTests
{
    private static AdapterInfo StaticAdapter(string dns = "") => new()
    {
        Id = "1", Name = "Ethernet", IsConnected = true, IsDhcp = false,
        CurrentIp = "192.168.0.100", CurrentSubnet = "255.255.255.0",
        CurrentGateway = "192.168.0.1", CurrentPrimaryDns = dns
    };

    private static ProjectProfile Plant(string gateway = "192.168.0.1", string mask = "255.255.255.0", string dns = "") =>
        ProjectProfileConversion.TryFromIpProfile(new IpProfile
        {
            Name = "Plant", IpAddress = "192.168.0.100", SubnetMask = mask, Gateway = gateway, PrimaryDns = dns
        })!;

    private static bool IsActiveOn(ProjectProfile profile, AdapterInfo adapter) => ProfileCurrentState.Matches(profile, adapter);

    [Fact]
    public void Active_WhenAddressMaskAndGatewayMatch()
        => Assert.True(IsActiveOn(Plant(), StaticAdapter()));

    [Fact]
    public void NotActive_WhenOnlyTheIpMatches_GatewayDiffers()
        => Assert.False(IsActiveOn(Plant(gateway: "192.168.0.254"), StaticAdapter()));

    [Fact]
    public void NotActive_WhenMaskDiffers()
        => Assert.False(IsActiveOn(Plant(mask: "255.255.0.0"), StaticAdapter()));

    [Fact]
    public void NotActive_WhenProfileHasNoGatewayButAdapterDoes()
        => Assert.False(IsActiveOn(Plant(gateway: ""), StaticAdapter()));

    [Fact]
    public void NotActive_WhenDnsIsKnownOnBothSidesAndDiffers()
        => Assert.False(IsActiveOn(Plant(dns: "8.8.8.8"), StaticAdapter(dns: "1.1.1.1")));

    [Fact]
    public void NotActive_WhenRequiredDnsCannotBeObserved()   // disconnected adapters read no DNS
        => Assert.False(IsActiveOn(Plant(dns: "8.8.8.8"), StaticAdapter(dns: "")));

    [Fact]
    public void StaticProfile_NotActive_OnDhcpAdapterWithTheSameAddress()
    {
        var adapter = StaticAdapter();
        adapter.IsDhcp = true;
        Assert.False(IsActiveOn(Plant(), adapter));
    }

    [Fact]
    public void DhcpProfile_DoesNotClaimCurrentPolicyWithoutDnsSourceEvidence()
    {
        var dhcp = new ProjectProfile { Name = "Office", Mode = "dhcp" };
        var adapter = StaticAdapter();
        Assert.False(IsActiveOn(dhcp, adapter));
        adapter.IsDhcp = true;
        Assert.False(IsActiveOn(dhcp, adapter));
    }

    // ── Ctrl+N labels ────────────────────────────────────────────

    private static ObservableCollection<ProjectProfile> Profiles(int count)
    {
        var list = new ObservableCollection<ProjectProfile>();
        for (int i = 0; i < count; i++) list.Add(new ProjectProfile { Name = $"P{i}", Mode = "dhcp" });
        return list;
    }

    private static string Label(ProjectProfile profile, ObservableCollection<ProjectProfile> list) =>
        (string)new ProfileShortcutConverter().Convert(new object[] { profile, list, list.Count }, typeof(string), null!, CultureInfo.InvariantCulture);

    [Fact]
    public void ShortcutLabels_FollowListPosition()
    {
        var profiles = Profiles(3);
        Assert.Equal(new[] { "Ctrl+1", "Ctrl+2", "Ctrl+3" }, profiles.Select(p => Label(p, profiles)));
    }

    [Fact]
    public void ShortcutLabels_EmptyPastTheLastHotkey()
    {
        var profiles = Profiles(MainViewModel.HotkeyProfileCount + 1);
        Assert.Equal("Ctrl+5", Label(profiles[MainViewModel.HotkeyProfileCount - 1], profiles));
        Assert.Equal("", Label(profiles[MainViewModel.HotkeyProfileCount], profiles));
    }

    [Fact]
    public void ShortcutLabels_RenumberAfterDelete()
    {
        var profiles = Profiles(3);
        profiles.RemoveAt(0);
        Assert.Equal(new[] { "Ctrl+1", "Ctrl+2" }, profiles.Select(p => Label(p, profiles)));
    }

    [Fact]
    public void ShortcutLabel_EmptyForAProfileOutsideTheList()
        => Assert.Equal("", Label(new ProjectProfile { Name = "Other" }, Profiles(2)));
}
