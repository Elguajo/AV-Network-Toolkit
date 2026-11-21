using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NetworkProfileManager.Models;
using NetworkProfileManager.Services;
using NetworkProfileManager.ViewModels;

namespace NetworkProfileManager.Tests;

[Collection("StaticState")]
public class ProfileRepositoryTests : IDisposable
{
    private readonly TestDataDirectoryFixture _dir = new();
    public void Dispose() => _dir.Dispose();

    private static string NewId() => $"test-{Guid.NewGuid():N}";

    [Fact]
    public void Load_ReturnsEmpty_WhenNoFileExists()
    {
        var repo = new ProfileRepository();
        var profiles = repo.Load(NewId());
        Assert.NotNull(profiles);
        Assert.Empty(profiles);
    }

    [Fact]
    public void SaveAndLoad_RoundTripsProfiles()
    {
        var repo = new ProfileRepository();
        var id = NewId();
        var input = new List<IpProfile>
        {
            new() { Name = "Home",   IpAddress = "192.168.1.10", SubnetMask = "255.255.255.0",
                    Gateway = "192.168.1.1", PrimaryDns = "8.8.8.8", SecondaryDns = "1.1.1.1" },
            new() { Name = "Office", IpAddress = "10.0.0.5",     SubnetMask = "255.255.0.0",
                    Gateway = "10.0.0.1" }
        };

        repo.Save(id, input);
        var loaded = repo.Load(id);

        Assert.Equal(2, loaded.Count);
        Assert.Equal("Home",         loaded[0].Name);
        Assert.Equal("192.168.1.10", loaded[0].IpAddress);
        Assert.Equal("8.8.8.8",      loaded[0].PrimaryDns);
        Assert.Equal("Office",       loaded[1].Name);
    }

    [Fact]
    public void Save_ThrowsWhenExceedingTwentyProfiles()
    {
        var repo = new ProfileRepository();
        var tooMany = Profiles(MainViewModel.MaxProfilesPerAdapter + 1);

        var ex = Assert.Throws<InvalidOperationException>(() => repo.Save(NewId(), tooMany));
        Assert.Equal("Error.MaxProfiles", ex.Message);
    }

    [Theory]
    [InlineData(6)]
    [InlineData(20)]
    public void Save_KeepsUpToTwentyProfilesInOrder(int count)
    {
        var repo = new ProfileRepository();
        var id = NewId();
        repo.Save(id, Profiles(count));

        var loaded = repo.Load(id);
        Assert.Equal(20, MainViewModel.MaxProfilesPerAdapter);
        Assert.Equal(Enumerable.Range(0, count).Select(i => $"P{i}"), loaded.Select(p => p.Name));
    }

    private static List<IpProfile> Profiles(int count) => Enumerable.Range(0, count).Select(i => new IpProfile
    {
        Name = $"P{i}", IpAddress = $"10.0.0.{i + 1}",
        SubnetMask = "255.0.0.0", Gateway = "10.0.0.254"
    }).ToList();

    [Theory]
    [InlineData("../../etc/passwd")]
    [InlineData("..\\..\\Windows\\System32")]
    [InlineData("name with spaces")]
    [InlineData("name:with:colons")]
    [InlineData("name/with/slash")]
    public void Save_SanitizesAdapterIdToPreventPathTraversal(string maliciousId)
    {
        var repo = new ProfileRepository();
        var profiles = new List<IpProfile>
        {
            new() { Name = "X", IpAddress = "1.1.1.1", SubnetMask = "255.255.255.0", Gateway = "1.1.1.1" }
        };

        repo.Save(maliciousId, profiles);

        Assert.True(Directory.Exists(_dir.Root));

        var parentOfRoot = Directory.GetParent(_dir.Root)!.FullName;
        var leakedOutside = Directory.EnumerateFiles(parentOfRoot, "passwd*", SearchOption.TopDirectoryOnly);
        Assert.Empty(leakedOutside);

        var matches = Directory.EnumerateFiles(_dir.Root, "profiles_*.json");
        Assert.NotEmpty(matches);
    }

    [Fact]
    public void Load_PreservesOriginalAndExistingBackup_WhenJsonCorrupted()
    {
        var repo = new ProfileRepository();
        var id = NewId();
        var file = Path.Combine(_dir.Root, $"profiles_{id}.json");
        File.WriteAllText(file, "{ this is not valid json");

        File.WriteAllText(file + ".bak", "previous backup");
        Assert.Throws<InvalidDataException>(() => repo.Load(id));
        Assert.Equal("{ this is not valid json", File.ReadAllText(file));
        Assert.Equal("previous backup", File.ReadAllText(file + ".bak"));
    }
}
