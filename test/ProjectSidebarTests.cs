using System.Globalization;
using NetworkProfileManager.Converters;
using NetworkProfileManager.Helpers;
using NetworkProfileManager.ViewModels;

namespace NetworkProfileManager.Tests;

// ADR-087 / UI-PROJECT-SIDEBAR-01: the Projects sidebar's Recent group and open-project summary line.
public class ProjectSidebarTests
{
    private const string Hall = @"D:\Projects\Hall\hall.avnet.json";
    private const string Gym = @"D:\Projects\School\gym.json";
    private const string Gone = @"E:\Old\gone.json";

    [Fact]
    public void RecentListsClosedFilesNewestFirstWithoutOpenOnes()
    {
        var items = RecentProjectItem.Build(new[] { Hall, Gym, Gone }, new[] { @"d:\projects\hall\HALL.avnet.json", null }, _ => true);
        Assert.Equal(new[] { Gym, Gone }, items.Select(i => i.Path));
        Assert.Equal("gym", items[0].Name);
        Assert.Equal(@"D:\Projects\School", items[0].Caption);
        Assert.Equal("hall", RecentProjectItem.Build(new[] { Hall }, Array.Empty<string?>(), _ => true)[0].Name);
        Assert.Equal(Loc.Format("Projects.RecentOpen", "gym"), items[0].AccessibleName);
    }

    [Fact]
    public void MissingFileStaysListedAndSaysSo()
    {
        var items = RecentProjectItem.Build(new[] { Gone }, Array.Empty<string?>(), path => path != Gone);
        var item = Assert.Single(items);
        Assert.False(item.Exists);
        Assert.Equal(Loc.Format("Projects.RecentMissing", @"E:\Old"), item.Caption);
    }

    [Theory]
    [InlineData(@"D:\Projects\School", @"D:\Projects\School")]
    [InlineData(@"D:\Work\Clients\School\Gym", @"…\School\Gym")]
    [InlineData(@"\\server\share\sites\hall", @"…\sites\hall")]
    public void LongFoldersKeepTheirEnd(string folder, string expected) => Assert.Equal(expected, RecentProjectItem.ShortFolder(folder));

    [Fact]
    public void NoRecentFilesGivesAnEmptyGroup()
    {
        Assert.Empty(RecentProjectItem.Build(Array.Empty<string>(), new[] { Hall }, _ => true));
        Assert.Empty(RecentProjectItem.Build(new[] { Hall }, new[] { Hall }, _ => true));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(4, 2)]
    public void SummaryCountsProfilesAndDevices(int profiles, int devices)
    {
        var text = new ProjectSidebarSummaryConverter().Convert(new object[] { profiles, devices }, typeof(string), null!, CultureInfo.InvariantCulture);
        var expected = Loc.Format("Projects.Summary",
            profiles == 1 ? Loc.Get("Projects.Profiles1") : Loc.Format("Projects.ProfilesN", profiles),
            devices == 1 ? Loc.Get("Projects.Devices1") : Loc.Format("Projects.DevicesN", devices));
        Assert.Equal(expected, text);
    }

    [Fact]
    public void SummaryToleratesMissingBindings()
    {
        var text = new ProjectSidebarSummaryConverter().Convert(new object[] { System.Windows.DependencyProperty.UnsetValue }, typeof(string), null!, CultureInfo.InvariantCulture);
        Assert.Equal(Loc.Format("Projects.Summary", Loc.Format("Projects.ProfilesN", 0), Loc.Format("Projects.DevicesN", 0)), text);
    }
}
