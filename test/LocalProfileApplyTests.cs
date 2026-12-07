using System.Collections.Immutable;
using System.IO;
using NetworkProfileManager.Helpers;
using NetworkProfileManager.Models;
using NetworkProfileManager.Services;
using NetworkProfileManager.ViewModels;

namespace NetworkProfileManager.Tests;

[Collection("StaticState")]
public sealed class LocalProfileApplyTests : IDisposable
{
    private readonly TestDataDirectoryFixture _dir = new();
    public void Dispose() => _dir.Dispose();
    private sealed class Surface : IProjectApplyBoundary, IProjectApplyJournal
    {
        internal ApplyAdapterSnapshot Current = ProjectApplyTests.Snapshot();
        internal ApplyAdapterIdentity? ListedIdentity;
        internal ProjectApplyRequest? Executed, Begun, Saved;
        internal int Executes, Begins, Finishes, Reads;
        internal bool Fail, FailFinish;
        public Task<ApplyAdapterSnapshot> ReadAsync(ApplyAdapterIdentity id, CancellationToken ct)
        { ct.ThrowIfCancellationRequested(); Reads++; return Task.FromResult(Current); }
        public void ValidateSupported(ApplyAdapterSnapshot before, ApplyIntent desired, bool recovery)
            => ProjectApplyPolicy.ValidateTransition(before, desired, recovery);
        public Task<ApplyExecutionResult> ExecuteAsync(ProjectApplyRequest request, CancellationToken ct)
        {
            Executes++; Executed = request; Current = ProjectApplyTests.Applied(Current, request.Desired);
            return Task.FromResult(new ApplyExecutionResult(Fail ? ApplyExecutionStatus.Failed : ApplyExecutionStatus.Finished, true, "CommandsFinished"));
        }
        public Task BeginAsync(ProjectApplyRequest request, CancellationToken ct) { Begins++; Begun = request; return Task.CompletedTask; }
        public Task FinishAsync(Guid id, ProjectApplyOutcome outcome)
        { Finishes++; return FailFinish ? Task.FromException(new IOException("fixture")) : Task.CompletedTask; }
        internal LocalProfileApplyService Service(Func<Guid, CancellationToken, Task>? warmUp = null) => new(this, this,
            _ => Task.FromResult<IReadOnlyList<ApplyAdapterIdentity>>(new[] { ListedIdentity ?? Current.Identity }),
            id => Saved is { } saved && saved.OperationId == id ? saved : throw new IOException(), 1, warmUp: warmUp);
    }
    private static IpProfile Profile() => new() { Name = "Fixture", IpAddress = "192.0.2.20", SubnetMask = "255.255.255.0", PrimaryDns = "192.0.2.55", SecondaryDns = "192.0.2.56" };

    // ADR-081: every saved profile is a project profile applied to the adapter selected on the left.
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
    private static ProjectViewModel ProjectWith(MainViewModel vm, params IpProfile[] profiles)
    {
        var project = new ProjectViewModel(new Dialogs());
        Assert.True(project.TryAddProfiles(profiles.Select(p => ProjectProfileConversion.TryFromIpProfile(p)!).ToList()));
        vm.ActiveProjectProvider = () => project;
        return project;
    }

    [Theory]
    [InlineData("button")][InlineData("hotkey")]
    public async Task SavedProfileEntryPointsSkipAnExactMatchWithoutHistoryOrConsent(string entry)
    {
        var s = new Surface();
        s.Current = ProjectApplyTests.Applied(s.Current, ProjectApplyTests.Intent()) with { Dad = new(3, true) };
        var id = s.Current.Identity.Id.ToString();
        var vm = new MainViewModel(() => new() { new() { Id = id, Name = "Ethernet fixture" } }, apply: s.Service());
        var project = ProjectWith(vm, Profile());
        var saved = Assert.Single(project.Profiles);
        int confirmations = 0;
        vm.ConfirmHandler = (_, _) => { confirmations++; return Task.FromResult(true); };

        // Row Apply and the tray both call ApplyProjectProfileAsync; Ctrl+N goes through the index.
        if (entry == "button") await vm.ApplyProjectProfileAsync(project, saved.Id);
        else await vm.ApplyProfileByIndexAsync(0);

        Assert.Equal(new ProjectApplyOutcome(ProjectApplyState.Complete, false, s.Current, "AlreadyMatchedAddressReady"), vm.LastApplyOutcome);
        Assert.Equal(1, s.Reads);
        Assert.Equal(0, confirmations);
        Assert.Equal(0, s.Begins);
        Assert.Equal(0, s.Executes);
        Assert.Equal(0, s.Finishes);
        Assert.Empty(new HistoryRepository().Load(id));
        Assert.False(vm.IsLoading);
        Assert.False(project.IsApplying);
        vm.Diagnostics.Dispose();
    }

    [Theory]
    [InlineData("offline-static", "AlreadyMatchedOffline")]
    [InlineData("dhcp-with-lease", "AlreadyMatchedAddressReady")]
    [InlineData("dhcp-no-lease", "AlreadyMatchedDhcp")]
    [InlineData("dhcp-apipa", "AlreadyMatchedDhcp")]
    [InlineData("offline-dhcp", "AlreadyMatchedOffline")]
    [InlineData("unknown-link", "AlreadyMatched")]
    public async Task AnExactMatchReportsTheObservedReadiness(string state, string stage)
    {
        var s = new Surface(); var profile = Profile();
        profile.IsDhcp = state.Contains("dhcp", StringComparison.Ordinal);
        s.Current = ProjectApplyTests.Applied(s.Current, LocalProfileApplyService.Intent(profile));
        s.Current = s.Current with { Dad = state == "unknown-link" ? null : new(3, !state.StartsWith("offline", StringComparison.Ordinal)) };
        if (state is "dhcp-no-lease" or "offline-static" or "offline-dhcp")
            s.Current = s.Current with { Addresses = ImmutableArray<ApplyAddress>.Empty };
        if (state == "dhcp-apipa")
            s.Current = s.Current with { Addresses = ImmutableArray.Create(new ApplyAddress("169.254.42.1", 16, "wellknown", "preferred")) };
        var result = await s.Service().RunAsync(s.Current.Identity.Id.ToString(), profile, null,
            _ => throw new InvalidOperationException("An exact match must not prompt."), default, skipMatchingSavedProfile: true);
        Assert.True(result.AlreadyMatched);
        Assert.Equal(stage, result.Outcome!.Stage);
        Assert.False(result.Outcome.MayHaveChanged);
        Assert.Equal(0, s.Begins + s.Executes + s.Finishes);
    }

    [Theory]
    [InlineData("dns-order")][InlineData("dns-count")][InlineData("dns-source")]
    [InlineData("gateway")][InlineData("gateway-metric")][InlineData("known-conflict")]
    public async Task MatchingAddressAloneStillRequiresReview(string difference)
    {
        var s = new Surface(); var profile = Profile();
        profile.IsDhcp = difference == "dns-source";
        s.Current = ProjectApplyTests.Applied(s.Current, LocalProfileApplyService.Intent(profile)) with { Dad = new(3, true) };
        s.Current = difference switch
        {
            "dns-order" => s.Current with { DnsServers = s.Current.DnsServers.Reverse().ToImmutableArray() },
            "dns-count" => s.Current with { DnsServers = s.Current.DnsServers.RemoveAt(1) },
            "dns-source" => s.Current with { DnsSource = "static", DnsServers = ImmutableArray.Create("192.0.2.55") },
            "gateway" => s.Current with { Routes = ProjectApplyTests.Snapshot().Routes },
            "gateway-metric" => s.Current with { Routes = ProjectApplyTests.Snapshot().Routes.Select(route => route with { Metric = 10 }).ToImmutableArray() },
            _ => s.Current with { Addresses = s.Current.Addresses.SetItem(0, s.Current.Addresses[0] with { State = "duplicate" }) }
        };
        if (difference == "gateway-metric") profile.Gateway = "192.0.2.1";
        int confirmations = 0;
        var result = await s.Service().RunAsync(s.Current.Identity.Id.ToString(), profile, null,
            _ => { confirmations++; return Task.FromResult(false); }, default, skipMatchingSavedProfile: true);
        Assert.False(result.AlreadyMatched);
        Assert.Equal(1, confirmations);
        Assert.Equal(0, s.Begins + s.Executes + s.Finishes);
    }

    // ADR-085 step 3: Apply once runs the row's apply path for the editor's values without storing them.
    [Fact]
    public async Task ApplyOnceAsksJournalsAndRecordsHistoryWithoutKeepingAProfile()
    {
        var s = new Surface();
        var id = s.Current.Identity.Id.ToString();
        var vm = new MainViewModel(() => new() { new() { Id = id, Name = "Ethernet fixture" } }, apply: s.Service());
        var project = new ProjectViewModel(new Dialogs());
        vm.ActiveProjectProvider = () => project;
        Assert.True(project.BeginProfileDraft(null));
        var draft = project.ProfileDraft!;
        draft.IsStatic = true; draft.Address = "192.0.2.20"; draft.Prefix = "24";
        var frozen = project.ProfileDraftForApplyOnce()!;
        bool accept = false; int confirmations = 0;
        vm.ConfirmHandler = (_, _) => { confirmations++; return Task.FromResult(accept); };

        Assert.False(await vm.ApplyProfileOnceAsync(project, frozen));
        Assert.Equal((1, 0, 0), (confirmations, s.Begins, s.Executes));
        Assert.Empty(new HistoryRepository().Load(id));

        accept = true;
        Assert.True(await vm.ApplyProfileOnceAsync(project, frozen));
        Assert.Equal((2, 1, 1), (confirmations, s.Begins, s.Executes));
        Assert.Equal("192.0.2.20", s.Executed!.Desired.Address);
        Assert.Equal(Loc.Get("Profiles.ApplyOnceName"), Assert.Single(new HistoryRepository().Load(id)).ProfileName);
        Assert.Empty(project.Profiles);
        Assert.False(project.HasUnsavedChanges);
        Assert.False(project.IsApplying);

        // Unlike a kept profile, Apply once does not skip an adapter that already matches.
        Assert.True(await vm.ApplyProfileOnceAsync(project, frozen));
        Assert.Equal((3, 2, 2), (confirmations, s.Begins, s.Executes));
        Assert.True(project.CloseProfileDraftAfterApply(draft));
        Assert.False(project.HasProfileDraft);
    }

    [Fact]
    public async Task ApplyOnceNeedsTheSelectedAdapter()
    {
        var s = new Surface();
        var vm = new MainViewModel(() => new(), apply: s.Service());
        var project = new ProjectViewModel(new Dialogs());
        var profile = new ProjectProfile { Name = "Once", Mode = "dhcp" };
        int confirmations = 0;
        vm.ConfirmHandler = (_, _) => { confirmations++; return Task.FromResult(true); };
        Assert.False(await vm.ApplyProfileOnceAsync(project, profile));
        Assert.Equal((0, 0), (confirmations, s.Executes));
    }

    [Fact]
    public async Task ReapplyAndEditedProjectProfileStillRequireConsentAndJournalChanges()
    {
        var s = new Surface();
        s.Current = ProjectApplyTests.Applied(s.Current, ProjectApplyTests.Intent()) with { Dad = new(3, true) };
        var id = s.Current.Identity.Id.ToString();
        var vm = new MainViewModel(() => new() { new() { Id = id, Name = "Ethernet fixture" } }, apply: s.Service());
        var project = ProjectWith(vm, Profile());
        var saved = Assert.Single(project.Profiles);
        int confirmations = 0;
        vm.ConfirmHandler = (_, _) => { confirmations++; return Task.FromResult(true); };

        await vm.ApplyProjectProfileAsync(project, saved.Id, forceReapply: true);
        Assert.Equal("NetworkVerified", vm.LastApplyOutcome!.Stage);
        Assert.True(vm.LastApplyOutcome.MayHaveChanged);
        Assert.Equal(1, confirmations);
        Assert.Equal(1, s.Begins);
        Assert.Equal(1, s.Executes);
        Assert.Single(new HistoryRepository().Load(id));

        var editor = new ProjectProfileEditor(saved) { Address = "192.0.2.21" };
        Assert.True(project.TryStoreProfile(editor));
        await vm.ApplyProjectProfileAsync(project, saved.Id);
        Assert.Equal(2, confirmations);
        await vm.ApplyProfileByIndexAsync(0);
        Assert.Equal(2, confirmations);   // already matched now: no prompt, no journal
        Assert.Equal(2, s.Begins);
        Assert.Equal(2, s.Executes);
        Assert.Equal("192.0.2.21", s.Executed!.Desired.Address);
        Assert.Equal(2, new HistoryRepository().Load(id).Count);
        vm.Diagnostics.Dispose();
    }

    [Fact]
    public async Task MissingProfileUntargetableAdapterOrBusyProjectNeverReadsTheAdapter()
    {
        var s = new Surface(); var id = s.Current.Identity.Id.ToString();
        var vm = new MainViewModel(() => new() { new() { Id = id, Name = "Ethernet fixture" } }, apply: s.Service());
        var project = ProjectWith(vm, Profile());
        var saved = Assert.Single(project.Profiles);

        await vm.ApplyProjectProfileAsync(project, Guid.NewGuid().ToString());
        await vm.ApplyProfileByIndexAsync(1);
        project.IsApplying = true;
        await vm.ApplyProjectProfileAsync(project, saved.Id);
        await vm.ApplyProfileByIndexAsync(0);
        project.IsApplying = false;
        vm.ActiveProjectProvider = () => null;
        await vm.ApplyProfileByIndexAsync(0);
        vm.SelectedAdapter = null;
        await vm.ApplyProjectProfileAsync(project, saved.Id);

        Assert.Equal(0, s.Reads + s.Begins + s.Executes + s.Finishes);
        Assert.Empty(new HistoryRepository().Load(id));
        vm.Diagnostics.Dispose();
    }

    [Theory]
    [InlineData("31", "")][InlineData("32", "")][InlineData("24", "169.254.42.10")]
    public async Task ProjectProfileApplyWouldRefuseIsStoppedBeforeReadingTheAdapter(string prefix, string dns)
    {
        var s = new Surface(); var id = s.Current.Identity.Id.ToString();
        var vm = new MainViewModel(() => new() { new() { Id = id, Name = "Ethernet fixture" } }, apply: s.Service());
        var project = ProjectWith(vm);
        var editor = new ProjectProfileEditor { Name = "Point to point", Mode = "static", Address = "192.0.2.20", Prefix = prefix };
        if (dns.Length > 0) { editor.DnsMode = "static"; editor.Dns1 = "192.0.2.53"; editor.Dns2 = dns; }
        Assert.True(project.TryStoreProfile(editor));
        await vm.ApplyProjectProfileAsync(project, Assert.Single(project.Profiles).Id);
        Assert.Equal(0, s.Reads + s.Begins + s.Executes + s.Finishes);
        Assert.False(project.IsApplying);
        vm.Diagnostics.Dispose();
    }

    [Fact]
    public async Task BusyMutationCannotReportAMatchingSnapshotAsTheResult()
    {
        var s = new Surface { Current = ProjectApplyTests.Applied(ProjectApplyTests.Snapshot(), ProjectApplyTests.Intent()) };
        using var lease = NetworkMutationLease.TryAcquire();
        Assert.NotNull(lease);
        var error = await Assert.ThrowsAsync<LocalApplyBlockedException>(() => s.Service().RunAsync(s.Current.Identity.Id.ToString(), Profile(), null,
            _ => throw new InvalidOperationException("A busy adapter must not prompt."), default, skipMatchingSavedProfile: true));
        Assert.Equal("Apply.Refused.Busy", error.Code);
        Assert.Equal(0, s.Reads + s.Begins + s.Executes + s.Finishes);
    }

    [Theory]
    [InlineData(true)][InlineData(false)]
    public async Task IncompleteOrStaleIdentitySnapshotsCannotReportAnExactMatch(bool staleIdentity)
    {
        var s = new Surface { Current = ProjectApplyTests.Applied(ProjectApplyTests.Snapshot(), ProjectApplyTests.Intent()) };
        if (staleIdentity) s.ListedIdentity = s.Current.Identity with { Alias = "Former name" };
        else s.Current = s.Current with { ClassificationComplete = false };
        var exception = await Record.ExceptionAsync(() => s.Service().RunAsync(s.Current.Identity.Id.ToString(), Profile(), null,
            _ => throw new Xunit.Sdk.XunitException("An unclassified profile must not prompt."), default, skipMatchingSavedProfile: true));
        if (staleIdentity) Assert.IsType<InvalidOperationException>(exception);
        else Assert.Equal("LocalApply.UnknownState", Assert.IsType<LocalApplyBlockedException>(exception).Code);
        Assert.Equal(1, s.Reads);
        Assert.Equal(0, s.Begins + s.Executes + s.Finishes);
    }

    [Fact]
    public async Task WarmUpStartsOnlyForExplicitSelectionAndCancelsWhenSelectionOrApplyChanges()
    {
        var s = new Surface(); var id = s.Current.Identity.Id.ToString();
        var secondId = Guid.NewGuid().ToString();
        var warming = new List<(Guid Adapter, CancellationToken Token)>();
        var vm = new MainViewModel(() => new() { new() { Id = id, Name = "Ethernet fixture" }, new() { Id = secondId, Name = "Other adapter" } },
            apply: s.Service((adapter, token) => { warming.Add((adapter, token)); return Task.Delay(Timeout.InfiniteTimeSpan, token); }));
        var target = vm.Adapters[0]; var other = vm.Adapters[1];
        Assert.Empty(warming);
        vm.Refresh();
        Assert.Empty(warming);

        var first = vm.WarmUpApplyForAdapterAsync(target);
        Assert.Equal(Guid.Parse(id), Assert.Single(warming).Adapter);
        vm.SelectedAdapter = other;
        await first;
        Assert.True(warming[0].Token.IsCancellationRequested);
        Assert.Equal(0, s.Reads);

        vm.SelectedAdapter = target;
        var second = vm.WarmUpApplyForAdapterAsync(target);
        ProjectWith(vm, Profile());
        await vm.ApplyProfileByIndexAsync(0);
        await second;
        Assert.Equal(2, warming.Count);
        Assert.True(warming[1].Token.IsCancellationRequested);
        Assert.Equal(1, s.Reads);
        Assert.Equal(0, s.Executes);
        vm.Diagnostics.Dispose();
    }
    [Fact]
    public async Task DeclineNeverJournalsOrMutatesAndSuccessfulApplyUsesObservedOriginal()
    {
        var s = new Surface(); var before = s.Current; var service = s.Service();
        var declined = await service.RunAsync(before.Identity.Id.ToString(), Profile(), null, _ => Task.FromResult(false), default);
        Assert.Null(declined.Outcome); Assert.Equal(0, s.Begins); Assert.Equal(0, s.Executes);
        var applied = await service.RunAsync(before.Identity.Id.ToString(), Profile(), null, review =>
        { Assert.Contains("192.0.2.53", review); Assert.Contains("192.0.2.55", review); return Task.FromResult(true); }, default);
        Assert.Equal(ProjectApplyState.Complete, applied.Outcome!.State); Assert.Equal(before, applied.Request.Before);
        Assert.Equal(1, s.Begins); Assert.Equal(1, s.Executes); Assert.Equal(applied.Request, s.Begun);
    }
    [Theory]
    [InlineData("no-address")][InlineData("automatic-dns")][InlineData("multiple-addresses")][InlineData("custom-route")]
    public async Task UnsupportedSourceFailsBeforeJournalOrMutationWithSpecificFeedback(string kind)
    {
        var s = new Surface(); var profile = Profile();
        s.Current = kind switch
        {
            "no-address" => s.Current with { Addresses = ImmutableArray<ApplyAddress>.Empty },
            "automatic-dns" => s.Current with { DnsSource = "automatic" },
            "multiple-addresses" => s.Current with { Addresses = s.Current.Addresses.Add(new("198.51.100.10", 24, "manual", "preferred")) },
            _ => s.Current with { Routes = s.Current.Routes.Add(new("203.0.113.0/24", "192.0.2.1", 1, "active", "netmgmt")) }
        };
        var error = await Assert.ThrowsAsync<LocalApplyBlockedException>(() => s.Service().RunAsync(s.Current.Identity.Id.ToString(), profile, null, _ => Task.FromResult(true), default));
        Assert.StartsWith("LocalApply.", error.Code); Assert.Equal(0, s.Executes); Assert.Equal(0, s.Begins);
    }
    [Fact]
    public async Task FailedMutationKeepsOriginalJournalAndNeverClaimsComplete()
    {
        var s = new Surface { Fail = true }; var original = s.Current;
        var result = await s.Service().RunAsync(original.Identity.Id.ToString(), Profile(), null, _ => Task.FromResult(true), default);
        Assert.Equal(ProjectApplyState.ApplyFailed, result.Outcome!.State); Assert.True(result.Outcome.MayHaveChanged);
        Assert.Equal(original, s.Begun!.Before); Assert.NotNull(result.Outcome.Observed);
    }
    [Fact]
    public async Task NewHistoryRecoversOriginalDnsFromItsExactJournal()
    {
        var s = new Surface(); var before = s.Current;
        var result = await s.Service().RunAsync(before.Identity.Id.ToString(), Profile(), null, _ => Task.FromResult(true), default);
        s.Saved = result.Request;
        var entry = new HistoryEntry { AdapterId = before.Identity.Id.ToString(), RecoveryOperationId = result.Request.OperationId };
        var recovered = await s.Service().RunAsync(before.Identity.Id.ToString(), new(), entry, _ => Task.FromResult(true), default);
        Assert.Equal(ProjectApplyState.Complete, recovered.Outcome!.State); Assert.True(recovered.Request.Recovery);
        Assert.Equal(before.DnsServers.ToArray(), s.Current.DnsServers.ToArray()); Assert.Equal(before.Addresses.ToArray(), s.Current.Addresses.ToArray());
    }
    [Fact]
    public async Task OldHistoryRequiresExplicitIncompleteRecoveryWarningAndLeavesDnsUntouched()
    {
        var s = new Surface(); var originalDns = s.Current.DnsServers;
        var entry = new HistoryEntry { AdapterId = s.Current.Identity.Id.ToString(), OldIp = "192.0.2.30", OldSubnet = "255.255.255.0" };
        var result = await s.Service().RunAsync(entry.AdapterId, new(), entry, review =>
        { Assert.Contains(Loc.Get("LocalApply.OldHistory"), review); return Task.FromResult(true); }, default);
        Assert.Equal("leave-unchanged", result.Request.Desired.DnsMode); Assert.Equal(originalDns, s.Current.DnsServers);
        Assert.Equal(ProjectApplyState.Complete, result.Outcome!.State);
    }
    [Fact]
    public async Task RecoveryNeverRetargetsAnotherAdaptersJournal()
    {
        var s = new Surface(); s.Saved = new(1, Guid.NewGuid(), DateTimeOffset.UtcNow, ProjectApplyTests.Snapshot(), ProjectApplyTests.Intent());
        await Assert.ThrowsAsync<LocalApplyBlockedException>(() => s.Service().RunAsync(s.Current.Identity.Id.ToString(), new(),
            new() { RecoveryOperationId = s.Saved.OperationId }, _ => Task.FromResult(true), default));
        Assert.Equal(0, s.Executes);
    }
    [Fact]
    public async Task MainApplyWithoutConfirmationHandlerFailsClosedAndExitCancelsPendingConsent()
    {
        var s = new Surface(); var id = s.Current.Identity.Id.ToString();
        var vm = new MainViewModel(() => new() { new() { Id = id, Name = "Fixture", CurrentIp = "192.0.2.10", CurrentSubnet = "255.255.255.0", CurrentPrimaryDns = "192.0.2.53" } }, apply: s.Service());
        await vm.ApplyAsync(); Assert.Equal(0, s.Executes); Assert.False(vm.IsLoading);
        var consent = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        vm.ConfirmHandler = (_, _) => consent.Task;
        var task = vm.ApplyAsync(); Assert.True(vm.IsLoading); Assert.False(vm.ConfirmApplicationExit());
        consent.SetResult(true); await task;
        Assert.Equal(0, s.Executes); Assert.True(vm.ConfirmApplicationExit()); vm.Diagnostics.Dispose();
    }
    [Fact]
    public async Task FinalJournalFailureDoesNotLoseVerifiedNetworkOutcome()
    {
        var s = new Surface { FailFinish = true };
        var result = await s.Service().RunAsync(s.Current.Identity.Id.ToString(), Profile(), null, _ => Task.FromResult(true), default);
        Assert.Equal(ProjectApplyState.Complete, result.Outcome!.State); Assert.True(result.Outcome.JournalUpdateFailed); Assert.NotNull(s.Begun);
    }
    [Theory]
    [InlineData(false)][InlineData(true)]
    public async Task MainHistoryUsesObservedSnapshotAndStorageFailureCannotUndoVerifiedOutcome(bool failHistory)
    {
        var s = new Surface(); var before = s.Current; var id = before.Identity.Id.ToString();
        var vm = new MainViewModel(() => new() { new() { Id = id, Name = "Stale display", CurrentIp = "198.51.100.99", CurrentSubnet = "255.255.255.0" } }, apply: s.Service());
        vm.ConfirmHandler = (_, _) => Task.FromResult(true);
        vm.SelectedAdapter!.EditIsDhcp = true;
        if (failHistory) Directory.CreateDirectory(Path.Combine(_dir.Root, $"history_{id}.json"));
        await vm.ApplyAsync();
        Assert.Equal(ProjectApplyState.Complete, vm.LastApplyOutcome!.State); Assert.NotNull(s.Begun);
        Assert.Equal(before, s.Begun.Before); Assert.False(vm.IsLoading);
        if (failHistory) Assert.Empty(vm.SelectedAdapter.History);
        else
        {
            var entry = Assert.Single(new HistoryRepository().Load(id));
            Assert.Equal(before.Addresses[0].Address, entry.OldIp);
            Assert.Equal(s.Begun.OperationId, entry.RecoveryOperationId);
        }
        vm.Diagnostics.Dispose();
    }
    [Fact]
    public void OldAndExtendedHistoryArraysBothRoundTrip()
    {
        var repo = new HistoryRepository(); var operation = Guid.NewGuid();
        repo.Append("fixture", new() { OldIp = "192.0.2.10" }); repo.Append("fixture", new() { RecoveryOperationId = operation });
        var entries = repo.Load("fixture"); Assert.Equal(operation, entries[0].RecoveryOperationId); Assert.Null(entries[1].RecoveryOperationId);
    }
}
