using NetworkProfileManager.Helpers;
using NetworkProfileManager.Models;
using NetworkProfileManager.ViewModels;

namespace NetworkProfileManager.Tests;

// ADR-085 step 3 (UI-PROFILE-PAGE-03): the profile editor takes over Manual network settings:
// presets, Paste IP and prefix, the IP Scanner draft and Apply once without keeping a profile.
[Collection("StaticState")]
public class ApplyOnceDraftTests : IDisposable
{
    private readonly TestDataDirectoryFixture _data = new();
    public void Dispose() => _data.Dispose();

    private sealed class Dialogs : IProjectDialogs
    {
        public string? OpenPath() => null;
        public string? ChooseFolder() => null;
        public string? SavePath(string? folder) => null;
        public bool ConfirmDiscard() => false;
        public bool ConfirmDelete() => true;
        public bool ConfirmOverwrite(string path) => true;
        public bool ConfirmDeleteDevice() => true;
        public bool ConfirmOpenDevice(string destination, bool isHttp, bool hostMismatch, bool unlinked) => false;
    }

    private static ProjectViewModel OpenDraft()
    {
        var vm = new ProjectViewModel(new Dialogs());
        Assert.True(vm.BeginProfileDraft(null));
        return vm;
    }

    [Fact]
    public void StaticPresetFillsTheFormAndNamesOnlyAnUnnamedDraft()
    {
        var draft = new ProjectProfileEditor { DnsMode = "static", Dns1 = "192.0.2.53" };
        var siemens = VendorPreset.All.Single(p => p.Name == "Siemens S7");
        draft.ApplyPreset(siemens);
        Assert.Equal(("Siemens S7", "static", "192.168.0.100", "24", "192.168.0.1"),
            (draft.Name, draft.Mode, draft.Address, draft.Prefix, draft.Gateway));
        Assert.Equal(("static", "192.0.2.53"), (draft.DnsMode, draft.Dns1)); // DNS is not part of a preset

        draft.Name = "Line 4 PLC";
        draft.ApplyPreset(VendorPreset.All.Single(p => p.Name == "Mitsubishi"));
        Assert.Equal(("Line 4 PLC", "192.168.3.100"), (draft.Name, draft.Address));
    }

    [Fact]
    public void DhcpPresetOnlySwitchesTheMode()
    {
        var draft = new ProjectProfileEditor { Name = "Kept", Mode = "static", Address = "192.0.2.10" };
        draft.ApplyPreset(VendorPreset.All.Single(p => p.IsDhcp));
        Assert.Equal(("Kept", "dhcp", "192.0.2.10"), (draft.Name, draft.Mode, draft.Address));
    }

    [Theory]
    [InlineData("192.0.2.20/24", "192.0.2.20", "24")]
    [InlineData(" 198.51.100.7/30 ", "198.51.100.7", "30")]
    public void PasteFillsAStaticAddressAndPrefix(string text, string address, string prefix)
    {
        var draft = new ProjectProfileEditor();
        Assert.True(draft.PasteAddressAndPrefix(text));
        Assert.Equal(("static", address, prefix), (draft.Mode, draft.Address, draft.Prefix));
    }

    [Theory]
    [InlineData(null)][InlineData("")][InlineData("192.0.2.20")][InlineData("192.0.2.20/31")][InlineData("192.0.2/24")][InlineData("text")]
    public void PasteOfOtherTextChangesNothing(string? text)
    {
        var draft = new ProjectProfileEditor { Address = "192.0.2.10", Prefix = "16" };
        Assert.False(draft.PasteAddressAndPrefix(text));
        Assert.Equal(("dhcp", "192.0.2.10", "16"), (draft.Mode, draft.Address, draft.Prefix));
    }

    [Theory]
    [InlineData("255.255.0.0", "16")][InlineData(null, "24")][InlineData("", "24")][InlineData("255.255.255.254", "24")]
    public void ScannerDraftIsANewStaticProfileOnTheAdapterPrefix(string? mask, string prefix)
    {
        var draft = ProjectProfileEditor.ForScannedAddress("192.0.2.77", mask);
        Assert.Equal(("", "static", "192.0.2.77", prefix, "", "leave-unchanged"),
            (draft.Name, draft.Mode, draft.Address, draft.Prefix, draft.Gateway, draft.DnsMode));
    }

    [Fact]
    public void ApplyOnceAllowsAnEmptyNameAndStoresNothing()
    {
        var vm = OpenDraft();
        var draft = vm.ProfileDraft!;
        draft.IsStatic = true; draft.Address = "192.0.2.20"; draft.Prefix = "24";

        var frozen = vm.ProfileDraftForApplyOnce();

        Assert.NotNull(frozen);
        Assert.Equal(Loc.Get("Profiles.ApplyOnceName"), frozen!.Name);
        Assert.Equal(("static", "192.0.2.20", 24), (frozen.Mode, frozen.Ipv4!.Address, frozen.Ipv4.PrefixLength));
        Assert.Equal("", draft.Name);
        Assert.Equal("", draft[nameof(ProjectProfileEditor.Name)]);
        Assert.Empty(vm.Profiles);
        Assert.False(vm.HasUnsavedChanges);
        Assert.True(vm.HasProfileDraft);
        Assert.Equal("", vm.ProfileDraftError);
    }

    [Fact]
    public void ApplyOnceKeepsANamedDraftsName()
    {
        var vm = OpenDraft();
        vm.ProfileDraft!.Name = "  Commissioning  ";
        vm.ProfileDraft.IsDhcp = true;
        Assert.Equal("Commissioning", vm.ProfileDraftForApplyOnce()!.Name);
    }

    [Fact]
    public void InvalidDraftIsNotFrozenForApply()
    {
        var vm = OpenDraft();
        var draft = vm.ProfileDraft!;
        draft.IsStatic = true; draft.Address = "192.0.2.300"; draft.Prefix = "24";

        Assert.Null(vm.ProfileDraftForApplyOnce());
        Assert.Equal(nameof(ProjectProfileEditor.Address), draft.FirstInvalidField);
        Assert.Equal(draft.Error, vm.ProfileDraftError);
        Assert.NotEmpty(draft[nameof(ProjectProfileEditor.Address)]);
        Assert.Empty(vm.Profiles);
    }

    [Fact]
    public void KeepingAfterApplyOnceStillRequiresAName()
    {
        var vm = OpenDraft();
        var draft = vm.ProfileDraft!;
        draft.IsDhcp = true;
        Assert.NotNull(vm.ProfileDraftForApplyOnce());

        Assert.False(vm.KeepProfileDraft());
        Assert.Equal(nameof(ProjectProfileEditor.Name), draft.FirstInvalidField);
        Assert.NotEmpty(draft[nameof(ProjectProfileEditor.Name)]);
        Assert.Empty(vm.Profiles);
    }

    [Fact]
    public void EditorClosesAfterApplyOnlyWhenTheAppliedDraftIsUnchanged()
    {
        var vm = OpenDraft();
        var draft = vm.ProfileDraft!;
        draft.IsDhcp = true;
        Assert.False(vm.CloseProfileDraftAfterApply(draft)); // never frozen for an apply
        Assert.NotNull(vm.ProfileDraftForApplyOnce());
        draft.Name = "Edited while applying";
        Assert.False(vm.CloseProfileDraftAfterApply(draft));
        Assert.True(vm.HasProfileDraft);

        Assert.NotNull(vm.ProfileDraftForApplyOnce());
        Assert.False(vm.CloseProfileDraftAfterApply(new ProjectProfileEditor()));
        Assert.True(vm.CloseProfileDraftAfterApply(draft));
        Assert.False(vm.HasProfileDraft);
        Assert.Empty(vm.Profiles);
    }
}
