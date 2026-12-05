using System.IO;
using NetworkProfileManager.Services;
using NetworkProfileManager.ViewModels;

namespace NetworkProfileManager.Tests;

// ADR-078/081: one Import. A JSON object is a project file opened through the project's own path;
// a JSON array is the old profile list format, previewed and added to the open project.
[Collection("StaticState")]
public sealed class UnifiedImportTests : IDisposable
{
    private readonly TestDataDirectoryFixture _dir = new();
    public void Dispose() => _dir.Dispose();

    private sealed class Dialogs : IProjectDialogs
    {
        public string? OpenPath() => null;
        public string? SavePath(string? folder) => null;
        public string? ChooseFolder() => null;
        public bool ConfirmDiscard() => false;
        public bool ConfirmDelete() => true;
        public bool ConfirmDeleteDevice() => true;
        public bool ConfirmOpenDevice(string destination, bool isHttp, bool hostMismatch, bool unlinked) => false;
        public bool ConfirmOverwrite(string path) => false;
    }

    private ProjectViewModel _project = new(new Dialogs());

    private (MainViewModel Vm, List<string> Projects, List<string> Previews) Create(bool accept = true)
    {
        var vm = new MainViewModel(() => new() { new() { Id = "fixture", Name = "Fixture" } });
        vm.ActiveProjectProvider = () => _project;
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
        Assert.Empty(_project.Profiles);
        Assert.False(_project.HasUnsavedChanges);
        vm.Diagnostics.Dispose();
    }

    [Fact]
    public async Task ProfileListKeepsTheExistingPreviewAndAddsToTheOpenProject()
    {
        var (vm, projects, previews) = Create();
        var path = Write("profiles.json", "[{\"Name\":\"Stage\",\"IpAddress\":\"192.0.2.100\",\"SubnetMask\":\"255.255.255.0\"}]");
        await vm.ImportProfilesFromFileAsync(path);
        Assert.Empty(projects);
        Assert.Single(previews);
        var added = Assert.Single(_project.Profiles);
        Assert.Equal("Stage", added.Name);
        Assert.Equal("192.0.2.100", added.Ipv4!.Address);
        Assert.Equal(24, added.Ipv4.PrefixLength);
        Assert.True(_project.HasUnsavedChanges);
        Assert.Empty(Directory.GetFiles(_dir.Root, "profiles_*.json"));   // the old per-adapter store is never written
        vm.Diagnostics.Dispose();
    }

    [Fact]
    public async Task DeclinedPreviewAddsNothing()
    {
        var (vm, _, previews) = Create(accept: false);
        await vm.ImportProfilesFromFileAsync(Write("profiles.json", "[{\"Name\":\"Stage\",\"IpAddress\":\"192.0.2.100\"}]"));
        Assert.Single(previews);
        Assert.Empty(_project.Profiles);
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
        Assert.Empty(_project.Profiles);
        vm.Diagnostics.Dispose();
    }

    [Fact]
    public async Task ProjectFileWithoutHandlerIsNotTreatedAsProfiles()
    {
        var (vm, _, previews) = Create();
        vm.ImportProjectHandler = null;
        await vm.ImportProfilesFromFileAsync(Write("hall.avnet.json", "{\"schemaVersion\":1}"));
        Assert.Empty(previews);
        Assert.Empty(_project.Profiles);
        vm.Diagnostics.Dispose();
    }

    [Fact]
    public async Task ProfileListWithoutAnOpenProjectAddsNothing()
    {
        var (vm, _, previews) = Create();
        vm.ActiveProjectProvider = () => null;
        Assert.False(vm.ImportProfilesCommand.CanExecute(null));
        await vm.ImportProfilesFromFileAsync(Write("profiles.json", "[{\"Name\":\"Stage\",\"IsDhcp\":true}]"));
        Assert.Empty(previews);
        Assert.Empty(_project.Profiles);
        vm.Diagnostics.Dispose();
    }
}
