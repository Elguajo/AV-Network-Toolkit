using System;
using NetworkProfileManager.Services;

namespace NetworkProfileManager.Tests;

/// <summary>
/// Defense-in-depth tests for NetworkService input validation.
/// These guard against netsh argument injection and malformed-input bugs.
/// We never invoke netsh itself in CI — only the validation surface.
/// </summary>
public class NetworkServiceValidationTests
{
    // ── EnsureValidAdapterName ─────────────────────────────────────

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t")]
    public void EnsureValidAdapterName_RejectsEmptyOrWhitespace(string? name)
    {
        Assert.Throws<ArgumentException>(() => NetworkService.EnsureValidAdapterName(name!));
    }

    [Theory]
    [InlineData("Ethernet\"")]                  // embedded double-quote
    [InlineData("Wi-Fi\nexec C:\\evil.bat")]    // newline injection
    [InlineData("Adapter\r\nmalicious")]        // CRLF
    [InlineData("Name\0Null")]                  // null byte
    [InlineData("With\x01control")]             // control char
    [InlineData("Tab\there")]                   // control: tab
    public void EnsureValidAdapterName_RejectsDangerousCharacters(string name)
    {
        var ex = Assert.Throws<ArgumentException>(() => NetworkService.EnsureValidAdapterName(name));
        // The invalid-character message, not the empty or too-long one (AUD-15: the Turkish fallback text is gone).
        Assert.StartsWith(NetworkProfileManager.Helpers.Loc.Get("Error.AdapterNameInvalidChar"), ex.Message);
    }

    [Fact]
    public void EnsureValidAdapterName_RejectsExcessiveLength()
    {
        var huge = new string('A', 257);
        Assert.Throws<ArgumentException>(() => NetworkService.EnsureValidAdapterName(huge));
    }

    [Theory]
    [InlineData("Ethernet")]
    [InlineData("Wi-Fi")]
    [InlineData("Ethernet 2")]
    [InlineData("Ağ Bağlantısı")]
    [InlineData("Local Area Connection")]
    [InlineData("vEthernet (Default Switch)")]
    public void EnsureValidAdapterName_AcceptsRealisticNames(string name)
    {
        var ex = Record.Exception(() => NetworkService.EnsureValidAdapterName(name));
        Assert.Null(ex);
    }

    // ── EnsureValidIp ──────────────────────────────────────────────

    [Theory]
    [InlineData("192.168.1.1")]
    [InlineData("10.0.0.0")]
    [InlineData("255.255.255.0")]
    [InlineData("0.0.0.0")]
    [InlineData("8.8.8.8")]
    public void EnsureValidIp_AcceptsValidIPv4(string ip)
    {
        var ex = Record.Exception(() => NetworkService.EnsureValidIp(ip, "ip"));
        Assert.Null(ex);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-an-ip")]
    [InlineData("256.0.0.1")]
    [InlineData("192.168.1")]               // legacy shorthand — must reject
    [InlineData("192.168.1.1.1")]
    [InlineData("192.168.1.-1")]
    [InlineData("192.168.1.1; evil")]
    [InlineData("192.168.1.1\nmalicious")]
    public void EnsureValidIp_RejectsInvalidStrings(string ip)
    {
        Assert.Throws<ArgumentException>(() => NetworkService.EnsureValidIp(ip, "ip"));
    }

    [Theory]
    [InlineData("::1")]
    [InlineData("2001:db8::1")]
    [InlineData("fe80::1")]
    public void EnsureValidIp_RejectsIPv6(string ip)
    {
        Assert.Throws<ArgumentException>(() => NetworkService.EnsureValidIp(ip, "ip"));
    }

    [Fact]
    public void LocalStaticEmptyDnsExplicitlyMeansLeaveUnchanged()
    {
        var intent = LocalProfileApplyService.Intent(new NetworkProfileManager.Models.IpProfile
        { IpAddress = "192.0.2.10", SubnetMask = "255.255.255.0" });
        Assert.Equal("leave-unchanged", intent.DnsMode); Assert.Empty(intent.DnsServers); Assert.Null(intent.Gateway);
    }
    [Theory]
    [InlineData("999.0.0.1", "255.255.255.0")]
    [InlineData("192.0.2.10", "garbage")]
    [InlineData("192.0.2.10", "255.0.255.0")]
    public void LocalTypedIntentRejectsInvalidAddressOrMask(string ip, string mask)
    {
        Assert.ThrowsAny<Exception>(() => LocalProfileApplyService.Intent(new NetworkProfileManager.Models.IpProfile
        { IpAddress = ip, SubnetMask = mask }));
    }
}
