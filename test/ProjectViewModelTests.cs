using System.IO;
using NetworkProfileManager.Helpers;
using NetworkProfileManager.Models;
using NetworkProfileManager.Services;
using NetworkProfileManager.ViewModels;

namespace NetworkProfileManager.Tests;

[Collection("StaticState")]
public class ProjectViewModelTests : IDisposable
{
    private readonly TestDataDirectoryFixture _legacy = new();
    private readonly string _root = Path.Combine(Path.GetTempPath(), "AVNetVM_" + Guid.NewGuid().ToString("N"));
    public ProjectViewModelTests() => Directory.CreateDirectory(_root);
    public void Dispose() { Directory.Delete(_root, true); _legacy.Dispose(); }
    private string FilePath => Path.Combine(_root, "project.avnet.json");

    private sealed class Dialogs : IProjectDialogs
    {
        public string? Open, Save, Folder;
        public bool Discard = true, Overwrite = true, Delete = true;
        public List<string> Remembered { get; } = new();
        public int OverwritePrompts, SavePickers;
        public string? OpenPath() => Open;
        public string? ChooseFolder() => Folder;
        public string? SavePath(string? folder) { SavePickers++; return Save; }
        public bool ConfirmDiscard() => Discard;
        public bool ConfirmDelete() => Delete;
        public bool ConfirmDeleteDevice() => Delete;
        public bool ConfirmOpenDevice(string destination, bool isHttp, bool hostMismatch, bool unlinked) => false;
        public bool ConfirmOverwrite(string path) { OverwritePrompts++; return Overwrite; }
        public void RememberProject(string path) => Remembered.Add(path);
    }

    [Fact]
    public void OnlySuccessfulSaveDismissesTheDeviceSavePrompt()
    {
        var dialogs = new Dialogs();
        var vm = new ProjectViewModel(dialogs);
        vm.DeviceEditor.Name = "Control panel";
        vm.DeviceEditor.WebUrl = "https://192.0.2.20/control";
        vm.KeepDeviceCommand.Execute(null);
        var prompt = vm.DeviceNotice;
        Assert.Equal(Loc.Get("Device.Kept"), prompt);

        vm.SaveCommand.Execute(null);
        Assert.Equal(prompt, vm.DeviceNotice);
        dialogs.Save = Path.Combine(_root, "missing", "project.avnet.json");
        vm.SaveCommand.Execute(null);
        Assert.NotEmpty(vm.Error);
        Assert.Equal(prompt, vm.DeviceNotice);
        Assert.True(vm.HasUnsavedChanges);

        dialogs.Save = FilePath;
        vm.SaveCommand.Execute(null);
        Assert.Empty(vm.Error);
        Assert.Empty(vm.DeviceNotice);
        Assert.Equal(Loc.Get("Ux.Saved"), vm.FileFeedback);
        Assert.False(vm.HasUnsavedChanges);
        Assert.Single(new ProjectStore().Open(FilePath).Data.Devices);
    }

    [Fact]
    public void RecentOpenValidatesTheFileAndRespectsUnsavedChanges()
    {
        var (vm, dialogs) = OpenSample();
        var original = vm.FilePath;
        var another = Path.Combine(_root, "another.avnet.json");
        new ProjectStore().Save(ProjectJsonTests.Sample(), another);
        vm.ProjectName = "Unsaved fixture";
        dialogs.Discard = false;
        vm.OpenRecentCommand.Execute(another);
        Assert.Equal(original, vm.FilePath);
        Assert.Equal("Unsaved fixture", vm.ProjectName);
        Assert.Single(dialogs.Remembered);

        dialogs.Discard = true;
        vm.OpenRecentCommand.Execute(Path.Combine(_root, "missing.avnet.json"));
        Assert.Equal(original, vm.FilePath);
        Assert.NotEmpty(vm.Error);
        vm.OpenRecentCommand.Execute(another);
        Assert.Equal(another, vm.FilePath);
        Assert.Equal(new[] { original, another }, dialogs.Remembered);
    }

    private (ProjectViewModel Vm, Dialogs Dialog) OpenSample()
    {
        new ProjectStore().Save(ProjectJsonTests.Sample(), FilePath);
        var dialogs = new Dialogs { Open = FilePath };
        var vm = new ProjectViewModel(dialogs);
        vm.OpenCommand.Execute(null);
        Assert.Empty(vm.Error);
        return (vm, dialogs);
    }

    [Fact]
    public void OpenChooseFolderAndSaveDoNotTouchLegacyStore()
    {
        var legacyPath = Path.Combine(_legacy.Root, "profiles_adapter.json");
        File.WriteAllText(legacyPath, "legacy sentinel");
        var (vm, dialogs) = OpenSample();
        dialogs.Folder = _root;
        var count = Directory.GetFiles(_root).Length;
        vm.ChooseFolderCommand.Execute(null);
        Assert.Equal(_root, vm.Folder);
        Assert.Equal(count, Directory.GetFiles(_root).Length);
        dialogs.Save = Path.Combine(_root, "copy.avnet.json");
        vm.SaveAsCommand.Execute(null);
        Assert.Empty(vm.Error);
        Assert.Equal("legacy sentinel", File.ReadAllText(legacyPath));
        Assert.Single(Directory.GetFiles(_legacy.Root));
        Assert.Equal(0, dialogs.OverwritePrompts);
    }

    [Fact]
    public void EditingProfileKeepsIdAndDeviceReference()
    {
        var (vm, dialogs) = OpenSample();
        vm.SelectedProfile = vm.Profiles[0];
        vm.Editor.Name = "Renamed";
        vm.Editor.Gateway = ""; // Explicit no-gateway intent in project editor.
        vm.Editor.DnsMode = "leave-unchanged";
        vm.KeepProfileCommand.Execute(null);
        Assert.Empty(vm.Error);
        dialogs.Save = FilePath;
        vm.SaveAsCommand.Execute(null);
        var result = new ProjectStore().Open(FilePath).Data;
        Assert.Equal("static", result.Profiles[0].Id);
        Assert.Equal("static", vm.Editor.Id);
        Assert.Equal("static", result.Devices[0].ProfileId);
        Assert.Equal("Renamed", result.Profiles[0].Name);
        Assert.Null(result.Profiles[0].Ipv4!.Gateway);
        Assert.Equal("leave-unchanged", result.Profiles[0].Ipv4!.Dns.Mode);
        Assert.Equal(1, dialogs.OverwritePrompts);
        Assert.False(vm.HasUnsavedChanges);
    }

    [Fact]
    public void CorruptOpenAndDeclinedDiscardPreserveCurrentProject()
    {
        var (vm, dialogs) = OpenSample();
        vm.ProjectName = "Draft";
        dialogs.Open = Path.Combine(_root, "broken.json"); File.WriteAllText(dialogs.Open, "broken");
        vm.OpenCommand.Execute(null);
        Assert.NotEmpty(vm.Error);
        Assert.Equal("Draft", vm.ProjectName);
        Assert.Equal(2, vm.Profiles.Count);
        dialogs.Open = FilePath; dialogs.Discard = false;
        vm.OpenCommand.Execute(null);
        Assert.Equal("Draft", vm.ProjectName);
        vm.NewCommand.Execute(null);
        Assert.Equal("Draft", vm.ProjectName);
    }

    [Fact]
    public void DeclinedOverwriteAndExternalEditPreserveTarget()
    {
        var (vm, dialogs) = OpenSample();
        var original = File.ReadAllBytes(FilePath);
        vm.ProjectName = "Changed"; dialogs.Save = FilePath; dialogs.Overwrite = false;
        vm.SaveAsCommand.Execute(null);
        Assert.Equal(original, File.ReadAllBytes(FilePath));
        Assert.True(vm.HasUnsavedChanges);
        dialogs.Overwrite = true; File.WriteAllText(FilePath, "external");
        vm.SaveAsCommand.Execute(null);
        Assert.NotEmpty(vm.Error);
        Assert.Equal("external", File.ReadAllText(FilePath));
        Assert.True(vm.HasUnsavedChanges);
    }

    [Fact]
    public void ReferencedProfileCannotBeDeleted()
    {
        var (vm, _) = OpenSample();
        vm.SelectedProfile = vm.Profiles[0];
        vm.DeleteProfileCommand.Execute(null);
        Assert.NotEmpty(vm.Error);
        Assert.Equal(2, vm.Profiles.Count);
    }

    [Fact]
    public void UnreferencedProfileDeletionRequiresConfirmation()
    {
        var (vm, dialogs) = OpenSample(); vm.SelectedProfile = vm.Profiles[1];
        dialogs.Delete = false; vm.DeleteProfileCommand.Execute(null);
        Assert.Equal(2, vm.Profiles.Count);
        dialogs.Delete = true; vm.DeleteProfileCommand.Execute(null);
        Assert.Single(vm.Profiles);
        Assert.True(vm.HasUnsavedChanges);
    }

    [Fact]
    public void PendingValidEditorIsIncludedInSaveAs()
    {
        var dialogs = new Dialogs { Save = FilePath };
        var vm = new ProjectViewModel(dialogs);
        var id = vm.Editor.Id;
        vm.Editor.Name = "DHCP profile";
        vm.SaveAsCommand.Execute(null);
        Assert.Empty(vm.Error);
        Assert.Equal(id, new ProjectStore().Open(FilePath).Data.Profiles[0].Id);
    }

    [Fact]
    public void InvalidPendingEditorCannotSaveOrLosePriorProfile()
    {
        var (vm, dialogs) = OpenSample(); vm.SelectedProfile = vm.Profiles[0];
        vm.Editor.Address = "invalid";
        dialogs.Save = Path.Combine(_root, "invalid.avnet.json");
        vm.SaveAsCommand.Execute(null);
        Assert.NotEmpty(vm.Error);
        Assert.False(File.Exists(dialogs.Save));
        Assert.Equal("192.0.2.10", vm.Profiles[0].Ipv4!.Address);
    }

    [Fact]
    public void SaveFailureLeavesDraftDirtyAndPathUnchanged()
    {
        var dialogs = new Dialogs { Save = FilePath };
        var vm = new ProjectViewModel(dialogs, new ProjectStore(_ => throw new IOException()));
        vm.ProjectName = "Draft";
        var previous = vm.FilePath;
        vm.SaveAsCommand.Execute(null);
        Assert.NotEmpty(vm.Error);
        Assert.Equal(previous, vm.FilePath);
        Assert.True(vm.HasUnsavedChanges);
        Assert.Empty(Directory.GetFiles(_root));
    }

    [Fact]
    public void EditorWithSecondaryOnlyDnsIsRejected()
    {
        var editor = new ProjectProfileEditor { Name = "Static", Mode = "static", Address = "192.0.2.10",
            DnsMode = "static", Dns2 = "192.0.2.53" };
        Assert.Throws<ProjectValidationException>(() => editor.Build());
    }

    [Fact]
    public void DetachedDraftIsIsolatedUntilValidatedCommitAndRetainsReferences()
    {
        var (vm, _) = OpenSample();
        var original = vm.Profiles[0];
        var draft = new ProjectProfileEditor(original) { Name = "Detached", Address = "invalid" };
        Assert.Same(original, vm.Profiles[0]); Assert.False(vm.HasUnsavedChanges);
        Assert.False(vm.TryStoreProfile(draft));
        Assert.Same(original, vm.Profiles[0]); Assert.False(vm.HasUnsavedChanges);
        draft.Address = "192.0.2.25";
        Assert.True(vm.TryStoreProfile(draft));
        Assert.Equal(original.Id, vm.Profiles[0].Id);
        Assert.Equal(original.Id, vm.Devices[0].ProfileId);
        Assert.True(vm.HasUnsavedChanges);
        Assert.Equal("192.0.2.10", new ProjectStore().Open(FilePath).Data.Profiles[0].Ipv4!.Address);
        Assert.Equal("192.0.2.25", vm.Profiles[0].Ipv4!.Address);
    }

    [Fact]
    public void DetachedCommitCannotOverwriteUnfinishedSharedEditor()
    {
        var (vm, _) = OpenSample(); vm.SelectedProfile = vm.Profiles[0];
        vm.Editor.Name = "Pending";
        Assert.False(vm.TryStoreProfile(new ProjectProfileEditor(vm.Profiles[1]) { Name = "Other" }));
        Assert.Equal("Pending", vm.Editor.Name); Assert.Equal("DHCP", vm.Profiles[1].Name);
    }

    [Fact]
    public void StandaloneApplyFreezesRetainedIntentWithoutSavingDraftOrTouchingLegacy()
    {
        var (vm, _) = OpenSample();
        var files = Directory.GetFiles(_legacy.Root);
        var profile = vm.ProfileForApply(vm.Profiles[0].Id);
        Assert.NotNull(profile); Assert.NotSame(profile, vm.Profiles[0]);
        profile.Ipv4!.Dns.Servers.Clear();
        Assert.Equal(2, vm.Profiles[0].Ipv4!.Dns.Servers.Count);
        Assert.False(vm.HasUnsavedChanges); Assert.Equal(files, Directory.GetFiles(_legacy.Root));
        vm.SelectedProfile = vm.Profiles[0]; vm.Editor.Name = "Pending";
        Assert.Null(vm.ProfileForApply(vm.Profiles[0].Id));
        Assert.Equal("Pending", vm.Editor.Name);
        Assert.NotNull(vm.ProfileForApply(vm.Profiles[1].Id));
        Assert.Null(vm.ProfileForApply("missing"));
    }

    [Fact]
    public void SaveUsesOpenedPathAndClearsFeedbackWhenEdited()
    {
        var (vm, dialogs) = OpenSample();
        vm.ProjectName = "Renamed project";
        vm.SaveCommand.Execute(null);
        Assert.Empty(vm.Error); Assert.Equal(0, dialogs.SavePickers);
        Assert.Equal(1, dialogs.OverwritePrompts); Assert.False(vm.HasUnsavedChanges);
        Assert.Equal("Renamed project", new ProjectStore().Open(FilePath).Data.Project.Name);
        Assert.NotEmpty(vm.FileFeedback); Assert.False(vm.SaveCommand.CanExecute(null));
        vm.ProjectName = "Next draft";
        Assert.Empty(vm.FileFeedback); Assert.True(vm.SaveCommand.CanExecute(null));
    }

    [Fact]
    public void FirstSaveCancellationRetainsDraftAndFirstSuccessUsesOnePicker()
    {
        var dialogs = new Dialogs(); var vm = new ProjectViewModel(dialogs) { ProjectName = "Draft" };
        vm.SaveCommand.Execute(null);
        Assert.True(vm.HasUnsavedChanges); Assert.Empty(Directory.GetFiles(_root)); Assert.Empty(vm.FileFeedback);
        dialogs.Save = FilePath; vm.SaveCommand.Execute(null);
        Assert.Equal(2, dialogs.SavePickers); Assert.False(vm.HasUnsavedChanges);
        vm.ProjectName = "Second"; vm.SaveCommand.Execute(null);
        Assert.Equal(2, dialogs.SavePickers); Assert.Empty(vm.Error);
    }

    [Fact]
    public void SaveDoesNotBypassDeclinedOverwriteOrExternalRevisionConflict()
    {
        var (vm, dialogs) = OpenSample(); var original = File.ReadAllBytes(FilePath);
        vm.ProjectName = "Draft"; dialogs.Overwrite = false; vm.SaveCommand.Execute(null);
        Assert.Equal(original, File.ReadAllBytes(FilePath)); Assert.True(vm.HasUnsavedChanges); Assert.Empty(vm.FileFeedback);
        dialogs.Overwrite = true;
        var sample = ProjectJsonTests.Sample(); var external = sample with { Project = sample.Project with { Name = "External edit" } };
        new ProjectStore().Save(external, FilePath, new ProjectStore().RevisionAt(FilePath));
        var changed = File.ReadAllBytes(FilePath); vm.SaveCommand.Execute(null);
        Assert.NotEmpty(vm.Error); Assert.Empty(vm.FileFeedback); Assert.True(vm.HasUnsavedChanges);
        Assert.Equal(changed, File.ReadAllBytes(FilePath)); Assert.Equal(0, dialogs.SavePickers);
    }

    [Fact]
    public void NormalSaveFailureRetainsOpenedFileAndUnsavedDocument()
    {
        new ProjectStore().Save(ProjectJsonTests.Sample(), FilePath); var original = File.ReadAllBytes(FilePath);
        var dialogs = new Dialogs { Open = FilePath };
        var vm = new ProjectViewModel(dialogs, new ProjectStore(_ => throw new IOException()));
        vm.OpenCommand.Execute(null); vm.ProjectName = "Draft"; vm.SaveCommand.Execute(null);
        Assert.Equal(original, File.ReadAllBytes(FilePath)); Assert.True(vm.HasUnsavedChanges);
        Assert.NotEmpty(vm.Error); Assert.Empty(vm.FileFeedback); Assert.Equal(0, dialogs.SavePickers);
    }
}
