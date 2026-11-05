using System.Collections.Immutable;
using System.Collections.ObjectModel;
using System.IO;
using NetworkProfileManager.Helpers;
using NetworkProfileManager.Models;
using NetworkProfileManager.Services;
using NetworkProfileManager.ViewModels;
using NetworkProfileManager.Views;

namespace NetworkProfileManager.Tests;

[Collection("StaticState")]
public sealed class ProfileFollowupTests : IDisposable
{
    private readonly TestDataDirectoryFixture _directory = new();
    public void Dispose() => _directory.Dispose();
    internal static ApplyAdapterSnapshot ManualLinkLocal()
    {
        var address = new ApplyAddress("169.254.42.10", 16, "manual", "preferred");
        return ProjectApplyTests.Snapshot() with { Dad = new(1, true), Addresses = [address],
            PersistentAddresses = [address], Routes = [] };
    }

    [Fact]
    public void ClassifiedManualLinkLocalCanSwitchDirectlyToStatic()
    {
        var before = ManualLinkLocal();
        Assert.Equal("link-local", ProjectApplyPolicy.RecoveryIntent(before).Mode);
        ProjectApplyPolicy.ValidateTransition(before, ProjectApplyTests.Intent(), false);
        var request = new ProjectApplyRequest(1, Guid.NewGuid(), DateTimeOffset.UtcNow.AddMinutes(2), before, ProjectApplyTests.Intent());
        ProjectApplyWire.ValidateRequest(request, DateTimeOffset.UtcNow);
        Assert.True(ProjectApplyVerification.Matches(request, ProjectApplyTests.Applied(before, request.Desired)));
    }

    [Theory]
    [InlineData("mask", nameof(DialogViewModel.SubnetMask))]
    [InlineData("secondary-only", nameof(DialogViewModel.PrimaryDns))]
    [InlineData("gateway", nameof(DialogViewModel.Gateway))]
    [InlineData("duplicate-dns", nameof(DialogViewModel.SecondaryDns))]
    [InlineData("network-address", nameof(DialogViewModel.IpAddress))]
    public void LocalEditorRejectsUnusableProfileAtItsField(string kind, string field)
    {
        var vm = new DialogViewModel { Name = "Fixture", IpAddress = "192.0.2.20", SubnetMask = "255.255.255.0" };
        switch (kind)
        {
            case "mask": vm.SubnetMask = "255.0.255.0"; break;
            case "secondary-only": vm.SecondaryDns = "192.0.2.53"; break;
            case "gateway": vm.Gateway = "198.51.100.1"; break;
            case "duplicate-dns": vm.PrimaryDns = vm.SecondaryDns = "192.0.2.53"; break;
            default: vm.IpAddress = "192.0.2.0"; break;
        }
        Assert.False(vm.IsValid);
        Assert.NotEmpty(vm[field]);
    }

    [Fact]
    public void ManualEditorRejectsBadDnsBeforeApply()
    {
        var vm = new AdapterViewModel(new() { Name = "Fixture" }, new ObservableCollection<ProfileViewModel>(), new ObservableCollection<HistoryEntry>());
        vm.EditIsDhcp = false; vm.EditIp = "192.0.2.20"; vm.EditSubnet = "255.255.255.0"; vm.EditPrimaryDns = "not-an-ip";
        Assert.False(vm.IsEditValid);
        Assert.NotEmpty(vm[nameof(vm.EditPrimaryDns)]);
    }

    [Theory]
    [InlineData("255.255.255.254", "192.0.2.20", "", nameof(DialogViewModel.SubnetMask))]
    [InlineData("255.255.255.255", "192.0.2.20", "", nameof(DialogViewModel.SubnetMask))]
    [InlineData("0.0.0.0", "192.0.2.20", "", nameof(DialogViewModel.SubnetMask))]
    [InlineData("255.255.255.0", "192.0.2.255", "", nameof(DialogViewModel.IpAddress))]
    [InlineData("255.255.255.0", "127.0.0.1", "", nameof(DialogViewModel.IpAddress))]
    [InlineData("255.255.0.0", "169.254.42.10", "", nameof(DialogViewModel.IpAddress))]
    [InlineData("255.255.255.0", "192.0.2.20", "192.0.2.20", nameof(DialogViewModel.Gateway))]
    [InlineData("255.255.255.0", "192.0.2.20", "192.0.2.0", nameof(DialogViewModel.Gateway))]
    [InlineData("255.255.255.0", "192.0.2.20", "192.0.2.255", nameof(DialogViewModel.Gateway))]
    public void LocalEditorExplainsUnsupportedSubnetHostAndGateway(string mask, string ip, string gateway, string field)
    {
        var vm = new DialogViewModel { Name = "Fixture", IpAddress = ip, SubnetMask = mask, Gateway = gateway };
        Assert.False(vm.IsValid); Assert.NotEmpty(vm[field]);
    }

    [Theory]
    [InlineData("", "", true)]
    [InlineData("192.0.2.53", "", true)]
    [InlineData("192.0.2.53", "192.0.2.54", true)]
    [InlineData("", "192.0.2.54", false)]
    [InlineData("192.0.2.53", "192.0.2.53", false)]
    [InlineData("127.0.0.1", "", false)]
    [InlineData("192.0.2.53", "169.254.42.10", false)]
    [InlineData("192.0.2.53", "224.0.0.1", false)]
    [InlineData("192.0.2.53", "not-an-ip", false)]
    [InlineData("192.0.2.053", "", false)]
    public void BothFormsMatchTypedDnsSemanticsAndDhcpIgnoresDisabledDrafts(string primary, string secondary, bool valid)
    {
        var profile = new IpProfile { Name = "Fixture", IpAddress = "192.0.2.20", SubnetMask = "255.255.255.0",
            PrimaryDns = primary, SecondaryDns = secondary };
        var dialog = new DialogViewModel { Name = profile.Name, IpAddress = profile.IpAddress, SubnetMask = profile.SubnetMask,
            PrimaryDns = primary, SecondaryDns = secondary };
        var manual = new AdapterViewModel(new() { Name = "Fixture" }, [], [])
        { EditIp = profile.IpAddress, EditSubnet = profile.SubnetMask, EditPrimaryDns = primary, EditSecondaryDns = secondary };
        Assert.Equal(valid, dialog.IsValid); Assert.Equal(valid, manual.IsEditValid);
        var error = Record.Exception(() => LocalProfileApplyService.Intent(profile));
        Assert.Equal(valid, error == null);
        if (!valid)
        {
            Assert.True(dialog[nameof(dialog.PrimaryDns)].Length > 0 || dialog[nameof(dialog.SecondaryDns)].Length > 0);
            Assert.True(manual[nameof(manual.EditPrimaryDns)].Length > 0 || manual[nameof(manual.EditSecondaryDns)].Length > 0);
        }
        dialog.IsDhcp = true; manual.EditIsDhcp = true;
        Assert.True(dialog.IsValid); Assert.True(manual.IsEditValid);
        Assert.Empty(dialog[nameof(dialog.PrimaryDns)]); Assert.Empty(dialog[nameof(dialog.SecondaryDns)]);
        Assert.Empty(manual[nameof(manual.EditPrimaryDns)]); Assert.Empty(manual[nameof(manual.EditSecondaryDns)]);
    }

    [Fact]
    public void CrossFieldCorrectionsNotifyValidityAndPreserveExistingInvalidRecords()
    {
        var repository = new ProfileRepository();
        repository.Save("fixture", [new() { Name = "Existing", IpAddress = "192.0.2.20", SubnetMask = "255.255.255.0", Gateway = "198.51.100.1" }]);
        var stored = repository.Load("fixture").Single();
        var vm = new DialogViewModel { Name = stored.Name, IpAddress = stored.IpAddress, SubnetMask = stored.SubnetMask, Gateway = stored.Gateway };
        Assert.False(vm.IsValid); Assert.NotEmpty(vm[nameof(vm.Gateway)]);
        var changes = new List<string?>(); vm.PropertyChanged += (_, e) => changes.Add(e.PropertyName);
        vm.SubnetMask = "255.0.0.0";
        Assert.False(vm.IsValid); // Different /8 networks still cannot share a gateway.
        vm.Gateway = "192.0.2.1";
        Assert.True(vm.IsValid); Assert.Empty(vm[nameof(vm.Gateway)]); Assert.Contains("", changes);
        Assert.Equal("198.51.100.1", repository.Load("fixture").Single().Gateway);
        var manual = new AdapterViewModel(new() { Name = "Fixture" }, [], [])
        { EditIp = "192.0.2.20", EditSubnet = "255.255.255.0", EditSecondaryDns = "192.0.2.54" };
        changes.Clear(); manual.PropertyChanged += (_, e) => changes.Add(e.PropertyName);
        Assert.False(manual.IsEditValid); manual.EditPrimaryDns = "192.0.2.53";
        Assert.True(manual.IsEditValid); Assert.Empty(manual[nameof(manual.EditPrimaryDns)]);
        Assert.Contains(nameof(manual.EditPrimaryDns), changes); Assert.Contains(nameof(manual.EditSecondaryDns), changes);
        Assert.Contains(nameof(manual.IsEditValid), changes);
    }

    private sealed class WorkerSurface : IProjectApplyBoundary
    {
        internal ApplyAdapterSnapshot Current = ManualLinkLocal();
        internal readonly List<IReadOnlyList<string>> Commands = [];
        public Task<ApplyAdapterSnapshot> ReadAsync(ApplyAdapterIdentity i, CancellationToken ct) => Task.FromResult(Current);
        public void ValidateSupported(ApplyAdapterSnapshot s, ApplyIntent d, bool recovery) => ProjectApplyPolicy.ValidateTransition(s, d, recovery);
        public Task<ApplyExecutionResult> ExecuteAsync(ProjectApplyRequest request, CancellationToken ct) =>
            ProjectApplyWorker.ExecuteAsync(request, ReadAsync, (args, _) =>
            { Commands.Add(args); Current = ProjectApplyTests.Applied(Current, request.Desired); return Task.CompletedTask; }, _ => Task.FromResult(true));
    }

    [Theory]
    [InlineData(false)][InlineData(true)]
    public async Task DirectSwitchAndRecoveryUseWorkerAndDurableOriginalWithoutIntermediateDhcp(bool replaceDns)
    {
        var surface = new WorkerSurface(); var original = surface.Current;
        var journal = new ProjectApplyJournal(Path.Combine(_directory.Root, "Recovery"));
        var service = new LocalProfileApplyService(surface, journal,
            _ => Task.FromResult<IReadOnlyList<ApplyAdapterIdentity>>([original.Identity]), journal.ReadSnapshot, 1);
        var profile = new IpProfile { Name = "Fixture", IpAddress = "192.0.2.20", SubnetMask = "255.255.255.0", Gateway = "192.0.2.1",
            PrimaryDns = replaceDns ? "192.0.2.55" : "" };
        int consents = 0;
        var applied = await service.RunAsync(original.Identity.Id.ToString(), profile, null,
            _ => { consents++; Assert.Empty(surface.Commands); return Task.FromResult(true); }, default);
        Assert.Equal(ProjectApplyState.Complete, applied.Outcome!.State); Assert.Equal(1, consents);
        Assert.Equal(ProjectApplyWire.Serialize(original), ProjectApplyWire.Serialize(journal.ReadSnapshot(applied.Request.OperationId).Before));
        Assert.Equal(replaceDns ? "static" : "leave-unchanged", applied.Request.Desired.DnsMode);
        Assert.Equal(replaceDns ? 2 : 1, surface.Commands.Count);
        Assert.DoesNotContain(surface.Commands, c => c.Contains("source=dhcp"));
        surface.Commands.Clear();
        var recovered = await service.RunAsync(original.Identity.Id.ToString(), new(),
            new() { AdapterId = original.Identity.Id.ToString(), RecoveryOperationId = applied.Request.OperationId },
            _ => { consents++; Assert.Empty(surface.Commands); return Task.FromResult(true); }, default);
        Assert.Equal(2, consents); Assert.Equal(ProjectApplyState.Complete, recovered.Outcome!.State);
        Assert.Equal("link-local", recovered.Request.Desired.Mode);
        Assert.True(ProjectApplyCoordinator.SameConfiguration(original, surface.Current));
        Assert.Equal(ProjectApplyWire.Serialize(original), ProjectApplyWire.Serialize(journal.ReadSnapshot(applied.Request.OperationId).Before));
    }

    [Theory]
    [InlineData("unknown")][InlineData("missing-persistence")][InlineData("wrong-origin")]
    [InlineData("wrong-prefix")][InlineData("tentative")][InlineData("extra-address")]
    [InlineData("custom-route")][InlineData("gateway")][InlineData("automatic-dns")]
    public async Task DirectSwitchStillRejectsUnclassifiedOrUnrestorableSourceBeforeCommands(string kind)
    {
        var before = ManualLinkLocal();
        before = kind switch
        {
            "unknown" => before with { ClassificationComplete = false },
            "missing-persistence" => before with { PersistentAddresses = [] },
            "wrong-origin" => before with { Addresses = [before.Addresses[0] with { Origin = "wellknown" }] },
            "wrong-prefix" => before with { Addresses = [before.Addresses[0] with { PrefixLength = 24 }] },
            "tentative" => before with { Addresses = [before.Addresses[0] with { State = "tentative" }] },
            "extra-address" => before with { Addresses = before.Addresses.Add(new("192.0.2.10", 24, "manual", "preferred")) },
            "custom-route" => before with { Routes = [new("198.51.100.0/24", "0.0.0.0", 1, "active", "netmgmt")] },
            "gateway" => before with { Routes = [new("0.0.0.0/0", "192.0.2.1", 1, "active", "netmgmt")] },
            _ => before with { DnsSource = "automatic" }
        };
        int commands = 0;
        var request = new ProjectApplyRequest(1, Guid.NewGuid(), DateTimeOffset.UtcNow.AddMinutes(2), before, ProjectApplyTests.Intent());
        var result = await ProjectApplyWorker.ExecuteAsync(request, (_, _) => Task.FromResult(before),
            (_, _) => { commands++; return Task.CompletedTask; }, _ => Task.FromResult(true));
        Assert.Equal(ApplyExecutionStatus.Failed, result.Status); Assert.False(result.MayHaveChanged); Assert.Equal(0, commands);
    }

    [Theory]
    [InlineData(false)][InlineData(true)]
    public async Task LinkLocalSourceCancellationOrChangedPreStateCannotRunACommand(bool changed)
    {
        var before = ManualLinkLocal(); int commands = 0, reads = 0;
        var request = new ProjectApplyRequest(1, Guid.NewGuid(), DateTimeOffset.UtcNow.AddMinutes(2), before, ProjectApplyTests.Intent());
        var result = await ProjectApplyWorker.ExecuteAsync(request, (_, _) => Task.FromResult(++reads == 1 ? before
                : before with { DnsServers = ["192.0.2.99"] }),
            (_, _) => { commands++; return Task.CompletedTask; }, _ => Task.FromResult(changed));
        Assert.Equal(changed ? ApplyExecutionStatus.Failed : ApplyExecutionStatus.Cancelled, result.Status);
        Assert.False(result.MayHaveChanged); Assert.Equal(0, commands);
        Assert.Equal(changed ? "PreStateChanged" : "Address", result.Stage);
    }

    private sealed class Surface : IProjectApplyBoundary, IProjectApplyJournal, IBrowserLauncher, IProjectApplyDialogs
    {
        internal ApplyAdapterSnapshot Current = ProjectApplyTests.Snapshot();
        internal bool FailFinish = true, NoDhcpLease;
        public Task<ApplyAdapterSnapshot> ReadAsync(ApplyAdapterIdentity i, CancellationToken ct) => Task.FromResult(Current);
        public void ValidateSupported(ApplyAdapterSnapshot s, ApplyIntent d, bool recovery) => ProjectApplyPolicy.ValidateTransition(s, d, recovery);
        public Task<ApplyExecutionResult> ExecuteAsync(ProjectApplyRequest r, CancellationToken ct)
        {
            Current = ProjectApplyTests.Applied(Current, r.Desired);
            if (NoDhcpLease && r.Desired.Mode == "dhcp") Current = Current with { Addresses = [], Dad = new(1, true) };
            return Task.FromResult(new ApplyExecutionResult(ApplyExecutionStatus.Finished, true, "Fixture"));
        }
        public Task BeginAsync(ProjectApplyRequest r, CancellationToken ct) => Task.CompletedTask;
        public Task FinishAsync(Guid id, ProjectApplyOutcome o) => FailFinish ? Task.FromException(new IOException("fixture")) : Task.CompletedTask;
        public void Open(string url) => throw new Exception("Browser should not be called");
        public bool Confirm(string review, bool recovery) => true;
    }

    [Theory]
    [InlineData("connected", true)][InlineData("connected", false)]
    [InlineData("offline", true)][InlineData("offline", false)]
    [InlineData("dhcp-no-lease", true)][InlineData("dhcp-no-lease", false)]
    public async Task RecoveryRetainsExactlyOneFinalJournalWarningOnlyWhenPersistenceFails(string kind, bool failFinish)
    {
        var s = new Surface { FailFinish = failFinish, NoDhcpLease = kind == "dhcp-no-lease" };
        if (kind == "offline") s.Current = s.Current with { Dad = new(3, false) };
        if (kind == "dhcp-no-lease") s.Current = s.Current with { Dad = new(1, true), Dhcp = true,
            Addresses = [], PersistentAddresses = [], Routes = [], DnsSource = "automatic", DnsServers = [] };
        var p = new ProjectProfile { Mode = "static", Name = "Fixture", Ipv4 = new() { Address = "192.0.2.20", PrefixLength = 24,
            Dns = new() { Mode = "static", Servers = ["192.0.2.55"] } } };
        var vm = new ProjectApplyViewModel(p, null, s, s, s,
            _ => Task.FromResult<IReadOnlyList<ApplyAdapterIdentity>>([s.Current.Identity]),
            () => Array.Empty<ProjectApplyRequest>(), s, verificationAttempts: 1, targetAdapterId: s.Current.Identity.Id);
        await vm.RefreshAsync(); await vm.ReviewAsync(false); await vm.ApplyAsync();
        Assert.Equal(failFinish, vm.Status.Contains(Loc.Get("Apply.JournalWarning")));
        await vm.ReviewAsync(true); await vm.ApplyAsync();
        Assert.Contains(Loc.Get(kind == "offline" ? "Apply.OfflinePolicyVerified"
            : kind == "dhcp-no-lease" ? "Apply.DhcpPolicyVerified" : "Apply.Recovered"), vm.Status);
        Assert.Equal(failFinish ? 1 : 0, vm.Status.Split(Loc.Get("Apply.JournalWarning")).Length - 1);
        Assert.DoesNotContain(Loc.Get("Apply.ManualRecovery"), vm.Status);
    }
}
