using NetworkProfileManager.Models;
using NetworkProfileManager.ViewModels;

namespace NetworkProfileManager.Tests;

// The in-page profile editor (Add, Edit, Save draft as profile) replaces the profile popup.
[Collection("StaticState")]
public class ProfileDraftTests : IDisposable
{
    private readonly TestDataDirectoryFixture _data = new();
    public void Dispose() => _data.Dispose();

    private sealed class Dialogs : IProjectDialogs
    {
        public bool Discard;
        public int DiscardPrompts;
        public string? OpenPath() => null;
        public string? ChooseFolder() => null;
        public string? SavePath(string? folder) => null;
        public bool ConfirmDiscard() { DiscardPrompts++; return Discard; }
        public bool ConfirmDelete() => true;
        public bool ConfirmOverwrite(string path) => true;
        public bool ConfirmDeleteDevice() => true;
        public bool ConfirmOpenDevice(string destination, bool isHttp, bool hostMismatch, bool unlinked) => false;
    }

    private static void FillStatic(ProjectProfileEditor draft, string name)
    {
        draft.Name = name; draft.IsStatic = true; draft.Address = "192.0.2.10"; draft.Prefix = "24";
    }

    [Fact]
    public void KeepStoresTheProfileAndClosesTheEditor()
    {
        var vm = new ProjectViewModel(new Dialogs());
        Assert.True(vm.BeginProfileDraft(null));
        Assert.True(vm.HasProfileDraft && vm.ProfileDraftIsNew);
        FillStatic(vm.ProfileDraft!, "Control LAN");

        Assert.True(vm.KeepProfileDraft());

        var kept = Assert.Single(vm.Profiles);
        Assert.Equal("Control LAN", kept.Name);
        Assert.Equal("static", kept.Mode);
        Assert.False(vm.HasProfileDraft);
        Assert.True(vm.HasUnsavedChanges);
    }

    [Fact]
    public void InvalidDraftStaysOpenWithAnErrorAndChangesNothing()
    {
        var vm = new ProjectViewModel(new Dialogs());
        vm.BeginProfileDraft(null);
        vm.ProfileDraft!.IsStatic = true;

        Assert.False(vm.KeepProfileDraft());

        Assert.True(vm.HasProfileDraft);
        Assert.NotEmpty(vm.ProfileDraftError);
        Assert.Empty(vm.Profiles);
        Assert.False(vm.HasUnsavedChanges);
        vm.ProfileDraft.Name = "Fixed";
        Assert.Equal(vm.ProfileDraft.Error, vm.ProfileDraftError);
    }

    [Fact]
    public void ModeRadiosSwitchBetweenDhcpAndStatic()
    {
        var draft = new ProjectProfileEditor();
        Assert.True(draft.IsDhcp);
        draft.IsStatic = true;
        Assert.Equal("static", draft.Mode);
        Assert.False(draft.IsDhcp);
        draft.IsStatic = false;
        Assert.Equal("static", draft.Mode);
        draft.IsDhcp = true;
        Assert.Equal("dhcp", draft.Mode);
    }

    [Fact]
    public void EditedDraftIsDiscardedOnlyAfterConfirmation()
    {
        var dialogs = new Dialogs();
        var vm = new ProjectViewModel(dialogs);
        vm.BeginProfileDraft(null);
        vm.ProfileDraft!.Name = "Unsaved";

        Assert.False(vm.CancelProfileDraft());
        Assert.False(vm.BeginProfileDraft(null));
        Assert.Equal("Unsaved", vm.ProfileDraft!.Name);
        Assert.Equal(2, dialogs.DiscardPrompts);
        Assert.False(vm.IsPristine);

        dialogs.Discard = true;
        Assert.True(vm.CancelProfileDraft());
        Assert.False(vm.HasProfileDraft);
        Assert.Empty(vm.Profiles);
    }

    [Fact]
    public void UntouchedDraftClosesWithoutAsking()
    {
        var dialogs = new Dialogs();
        var vm = new ProjectViewModel(dialogs);
        vm.BeginProfileDraft(null);
        Assert.True(vm.BeginProfileDraft(null));
        Assert.True(vm.CancelProfileDraft());
        Assert.Equal(0, dialogs.DiscardPrompts);
    }

    [Fact]
    public void EditingKeepsTheProfileIdAndReplacesIt()
    {
        var vm = new ProjectViewModel(new Dialogs());
        vm.BeginProfileDraft(null);
        FillStatic(vm.ProfileDraft!, "Before");
        vm.KeepProfileDraft();
        var original = vm.Profiles[0];

        Assert.True(vm.BeginProfileDraft(original));
        Assert.False(vm.ProfileDraftIsNew);
        vm.ProfileDraft!.Name = "After";
        Assert.True(vm.KeepProfileDraft());

        var edited = Assert.Single(vm.Profiles);
        Assert.Equal(original.Id, edited.Id);
        Assert.Equal("After", edited.Name);
    }

    [Fact]
    public void DeletingTheEditedProfileClosesItsEditor()
    {
        var vm = new ProjectViewModel(new Dialogs());
        vm.BeginProfileDraft(null);
        FillStatic(vm.ProfileDraft!, "Gone");
        vm.KeepProfileDraft();
        var profile = vm.Profiles[0];
        vm.BeginProfileDraft(profile);

        vm.SelectedProfile = profile;
        vm.DeleteProfileCommand.Execute(null);

        Assert.Empty(vm.Profiles);
        Assert.False(vm.HasProfileDraft);
    }

    [Fact]
    public void SeededDraftIsANewProfile()
    {
        var vm = new ProjectViewModel(new Dialogs());
        var seed = new ProjectProfileEditor();
        FillStatic(seed, "From manual");

        Assert.True(vm.BeginProfileDraft(null, seed));

        Assert.Same(seed, vm.ProfileDraft);
        Assert.True(vm.ProfileDraftIsNew);
        Assert.False(vm.HasInlineEdits);
    }

    [Fact]
    public void ClosingATabOrExitingAsksAboutAnEditedDraft()
    {
        var dialogs = new Dialogs();
        var first = new ProjectViewModel(dialogs);
        var tabs = new ProjectTabsViewModel(first.CreateSibling, dialogs, initial: first);
        tabs.NewTab();
        var second = tabs.Active;
        second.BeginProfileDraft(null);
        second.ProfileDraft!.Name = "Unsaved";

        Assert.True(second.HasInlineEdits);
        Assert.False(tabs.Close(second));
        Assert.False(tabs.PrepareExit());
        Assert.Contains(second, tabs.Tabs);

        dialogs.Discard = true;
        Assert.True(tabs.Close(second));
        Assert.DoesNotContain(second, tabs.Tabs);
    }
}
