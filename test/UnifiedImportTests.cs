using System.IO;
using NetworkProfileManager.Services;
using NetworkProfileManager.ViewModels;

namespace NetworkProfileManager.Tests;

// ADR-078: one Import for both stores. A JSON array is a local profile list,
// a JSON object is a project file opened through the project's own path.
[Collection("StaticState")]
public sealed class UnifiedImportTests : IDisposable
{
    private readonly TestDataDirectoryFixture _dir = new();
    public void Dispose() => _dir.Dispose();

    private (MainViewModel Vm, List<string> Projects, List<string> Previews) Create(bool accept = true)
    {
        var vm = new MainViewModel(() => new() { new() { Id = "fixture", Name = "Fixture" } });
        var projects = new List<string>();
        var previews = new List<string>();
        vm.ImportProjectHandler = projects.Add;
        vm.ConfirmImportHandler = (detail, _) => { previews.Add(detail); return Task.FromResult(accept); };
        return (vm, projects, previews);
    }

    private string Write(string name, string json)
    {
        var path = Path.Combine(_dir.Root, name);
        File.WriteAllText(path, json);
        return path;
    }

    [Fact]
    public async Task ProjectFileGoesToProjectOpenAndLeavesLocalProfilesAlone()
    {
        var (vm, projects, previews) = Create();
        var path = Write("hall.avnet.json", "{\"schemaVersion\":1,\"project\":{\"name\":\"Hall\"},\"profiles\":[],\"devices\":[]}");
        await vm.ImportProfilesFromFileAsync(path);
        Assert.Equal(path, Assert.Single(projects));
        Assert.Empty(previews);
        Assert.Empty(vm.SelectedAdapter!.Profiles);
        Assert.Empty(new ProfileRepository().Load("fixture"));
        vm.Diagnostics.Dispose();
    }

    [Fact]
    public async Task ProfileListKeepsTheExistingPreviewAndAddsLocally()
    {
        var (vm, projects, previews) = Create();
        var path = Write("profiles.json", "[{\"Name\":\"Stage\",\"IpAddress\":\"192.0.2.100\",\"SubnetMask\":\"255.255.255.0\"}]");
        await vm.ImportProfilesFromFileAsync(path);
        Assert.Empty(projects);
        Assert.Single(previews);
        Assert.Equal("Stage", Assert.Single(vm.SelectedAdapter!.Profiles).Name);
        Assert.Equal("Stage", Assert.Single(new ProfileRepository().Load("fixture")).Name);
        vm.Diagnostics.Dispose();
    }

    [Fact]
    public async Task DeclinedPreviewAddsNothing()
    {
        var (vm, _, previews) = Create(accept: false);
        await vm.ImportProfilesFromFileAsync(Write("profiles.json", "[{\"Name\":\"Stage\",\"IpAddress\":\"192.0.2.100\"}]"));
        Assert.Single(previews);
        Assert.Empty(vm.SelectedAdapter!.Profiles);
        vm.Diagnostics.Dispose();
    }

    [Theory]
    [InlineData("{broken")]
    [InlineData("42")]
    public async Task UnreadableOrScalarFileChangesNothing(string json)
    {
        var (vm, projects, previews) = Create();
        await vm.ImportProfilesFromFileAsync(Write("bad.json", json));
        Assert.Empty(projects);
        Assert.Empty(vm.SelectedAdapter!.Profiles);
        vm.Diagnostics.Dispose();
    }

    [Fact]
    public async Task ProjectFileWithoutHandlerIsNotTreatedAsProfiles()
    {
        var (vm, _, previews) = Create();
        vm.ImportProjectHandler = null;
        await vm.ImportProfilesFromFileAsync(Write("hall.avnet.json", "{\"schemaVersion\":1}"));
        Assert.Empty(previews);
        Assert.Empty(vm.SelectedAdapter!.Profiles);
        vm.Diagnostics.Dispose();
    }
}
