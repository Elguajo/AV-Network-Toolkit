using NetworkProfileManager.Helpers;
using NetworkProfileManager.Models;
using NetworkProfileManager.ViewModels;

namespace NetworkProfileManager.Tests;

public class UxEfficiencyTests
{
    [Theory]
    [InlineData(" 192.0.2.20/24\r\n", "255.255.255.0")]
    [InlineData("192.0.2.20/23", "255.255.254.0")]
    [InlineData("192.0.2.20/1", "128.0.0.0")]
    public void CidrProducesOneAddressAndItsExactMask(string input, string expected)
    {
        Assert.True(Ipv4Entry.TryReadCidr(input, out var ip, out var mask));
        Assert.Equal("192.0.2.20", ip);
        Assert.Equal(expected, mask);
    }

    [Theory]
    [InlineData("192.0.2/24")]
    [InlineData("192.0.2.020/24")]
    [InlineData("192.0.2.20/31")]
    [InlineData("192.0.2.20/32")]
    [InlineData("192.0.2.20/0")]
    [InlineData("192.0.2.20/24/25")]
    [InlineData("https://192.0.2.20/24")]
    public void InvalidOrUnsupportedCidrLeavesNoPartialValue(string input)
    {
        Assert.False(Ipv4Entry.TryReadCidr(input, out var ip, out var mask));
        Assert.Empty(ip);
        Assert.Empty(mask);
    }

    [Fact]
    public void ImportPreviewExplainsMissingNamesDuplicatesAndInvalidAddresses()
    {
        // ADR-081: no per-adapter capacity any more; every valid entry becomes a project profile.
        var draft = new IpProfile { Name = "Draft", IpAddress = "192.0.2.20", SubnetMask = "255.0.255.0" };
        var preview = MainViewModel.PreviewImport(new[] { "A", "B" },
            [new() { Name = "a" }, new() { Name = "Bad IP" }, draft, new() { Name = "" },
             new() { Name = "Stage", IpAddress = "192.0.2.21", SubnetMask = "255.255.255.0" }, new() { Name = "stage", IsDhcp = true }]);
        var added = Assert.Single(preview.Additions);
        Assert.Equal("Stage", added.Name); Assert.Equal("static", added.Mode);
        Assert.Collection(preview.Notes,
            note => Assert.Equal((1, "Uxs.ImportDuplicate"), note),
            note => Assert.Equal((2, "Uxs.ImportInvalidAddress"), note),
            note => Assert.Equal((3, "Uxs.ImportInvalidAddress"), note),
            note => Assert.Equal((4, "Uxs.ImportMissingName"), note),
            note => Assert.Equal((6, "Uxs.ImportDuplicate"), note));
    }
}
