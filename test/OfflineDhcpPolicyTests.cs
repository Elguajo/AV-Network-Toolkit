using System.Collections.Immutable;
using System.IO;
using NetworkProfileManager.Models;
using NetworkProfileManager.Services;

namespace NetworkProfileManager.Tests;

// APPLY-OFFLINE-01: on an unplugged adapter Windows accepts `netsh set address source=static`
// but keeps DHCP enabled next to the manual address. The worker must turn the stored DHCP
// flag off only for that observed offline mixed state, and must prove the result is static.
[Collection("StaticState")]
public sealed class OfflineDhcpPolicyTests
{
    private static readonly ApplyAdapterSnapshot OfflineDhcp = ProjectApplyTests.Snapshot() with
    {
        Dad = new(3, false), Dhcp = true, DnsSource = "automatic", DnsServers = ImmutableArray<string>.Empty,
        Addresses = ImmutableArray.Create(new ApplyAddress("169.254.42.10", 16, "wellknown", "tentative")),
        PersistentAddresses = ImmutableArray<ApplyAddress>.Empty, Routes = ImmutableArray<ApplyRoute>.Empty
    };
    private static readonly ApplyAddress Manual = new("192.0.2.20", 24, "manual", "tentative");
    private static readonly ApplyAdapterSnapshot Mixed = OfflineDhcp with
    {
        Addresses = ImmutableArray.Create(Manual), PersistentAddresses = ImmutableArray.Create(Manual),
        Routes = ImmutableArray.Create(new ApplyRoute("0.0.0.0/0", "192.0.2.1", 1, "active", "netmgmt"),
            new ApplyRoute("0.0.0.0/0", "192.0.2.1", 1, "persistent", "persistent"))
    };
    private static readonly ApplyAdapterSnapshot StoredStatic = Mixed with { Dhcp = false, DnsSource = "none" };

    private static ProjectApplyRequest Request(string mode = "static") => new(1, Guid.NewGuid(), DateTimeOffset.UtcNow.AddMinutes(2), OfflineDhcp,
        mode == "dhcp" ? new ApplyIntent("dhcp", null, 0, null, "automatic", ImmutableArray<string>.Empty)
            : new ApplyIntent("static", "192.0.2.20", 24, "192.0.2.1", "none", ImmutableArray<string>.Empty));

    private sealed class Adapter
    {
        internal ApplyAdapterSnapshot Current = OfflineDhcp;
        internal ApplyAdapterSnapshot AfterAddress = Mixed;
        internal ApplyAdapterSnapshot AfterFlag = StoredStatic;
        internal readonly List<IReadOnlyList<string>> Commands = new();
        internal readonly List<Guid> FlagWrites = new();
        internal bool FlagThrows;

        internal Task<ApplyExecutionResult> RunAsync(ProjectApplyRequest request) => ProjectApplyWorker.ExecuteAsync(request,
            (_, _) => Task.FromResult(Current),
            (args, _) => { if (Commands.Count == 0) Current = AfterAddress; Commands.Add(args); return Task.CompletedTask; },
            _ => Task.FromResult(true),
            disableDhcpPolicy: (id, _) =>
            {
                FlagWrites.Add(id.Id);
                if (FlagThrows) throw new IOException("private registry detail");
                Current = AfterFlag;
                return Task.CompletedTask;
            });
    }

    [Fact]
    public async Task OfflineMixedStateTurnsOffStoredDhcpOnceThenContinuesWithDns()
    {
        var adapter = new Adapter(); var request = Request();
        var result = await adapter.RunAsync(request);
        Assert.Equal(ApplyExecutionStatus.Finished, result.Status); Assert.Equal("CommandsFinished", result.Stage);
        Assert.Equal(new[] { request.Before.Identity.Id }, adapter.FlagWrites);
        Assert.Equal(2, adapter.Commands.Count);
        Assert.Contains("source=static", adapter.Commands[0]); Assert.Contains("dnsservers", adapter.Commands[1]);
    }

    [Fact]
    public async Task FlagThatDoesNotTakeEffectFailsBeforeDnsAndKeepsMutationUncertainty()
    {
        var adapter = new Adapter { AfterFlag = Mixed };
        var result = await adapter.RunAsync(Request());
        Assert.Equal(ApplyExecutionStatus.Failed, result.Status); Assert.True(result.MayHaveChanged);
        Assert.Equal("Address", result.Stage); Assert.Single(adapter.Commands); Assert.Single(adapter.FlagWrites);
    }

    [Fact]
    public async Task FlagWriteFailureIsReportedWithoutPrivateDetail()
    {
        var adapter = new Adapter { FlagThrows = true };
        var result = await adapter.RunAsync(Request());
        Assert.Equal(ApplyExecutionStatus.Failed, result.Status); Assert.True(result.MayHaveChanged);
        Assert.Equal("Address", result.Stage); Assert.Single(adapter.Commands);
    }

    [Fact]
    public async Task AdapterReplacedAfterAddressCommandIsNeverWritten()
    {
        var other = Mixed with { Identity = Mixed.Identity with { Id = Guid.NewGuid() } };
        var adapter = new Adapter { AfterAddress = other };
        var result = await adapter.RunAsync(Request());
        Assert.Equal("AdapterChanged", result.Stage); Assert.Empty(adapter.FlagWrites); Assert.Single(adapter.Commands);
    }

    [Theory]
    [InlineData("netsh-already-static")][InlineData("cable-connected")][InlineData("dhcp-intent")]
    public async Task StoredDhcpFlagIsLeftAloneOutsideTheOfflineMixedState(string kind)
    {
        var adapter = kind switch
        {
            "netsh-already-static" => new Adapter { AfterAddress = StoredStatic },
            "cable-connected" => new Adapter { AfterAddress = Mixed with { Dad = new(3, true) } },
            _ => new Adapter { AfterAddress = OfflineDhcp }
        };
        var result = await adapter.RunAsync(Request(kind == "dhcp-intent" ? "dhcp" : "static"));
        Assert.Equal(ApplyExecutionStatus.Finished, result.Status); Assert.Empty(adapter.FlagWrites);
    }

    [Fact]
    public async Task WithoutTheProductionHookTheWorkerKeepsItsPreviousBehavior()
    {
        var request = Request(); var current = OfflineDhcp; var commands = 0;
        var result = await ProjectApplyWorker.ExecuteAsync(request, (_, _) => Task.FromResult(current),
            (_, _) => { if (commands++ == 0) current = Mixed; return Task.CompletedTask; }, _ => Task.FromResult(true));
        Assert.Equal(ApplyExecutionStatus.Finished, result.Status); Assert.Equal(2, commands);
    }

    [Fact]
    public void FlagIsWrittenOnlyUnderTheAdaptersOwnInterfaceKey()
    {
        var id = Guid.Parse("48d9c991-b039-4925-9c5f-55b342b4847b");
        Assert.Equal(@"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces\{48d9c991-b039-4925-9c5f-55b342b4847b}",
            ProjectApplyElevation.InterfaceKeyPath(id));
    }

    [Fact]
    public void StoredStaticResultPassesOfflineVerificationButTheMixedStateDoesNot()
    {
        var request = Request() with { Before = OfflineDhcp };
        var apipaBeside = StoredStatic with { Addresses = StoredStatic.Addresses.Add(new("169.254.42.10", 16, "wellknown", "tentative")) };
        Assert.True(ProjectApplyVerification.MatchesOfflinePolicy(request, StoredStatic));
        Assert.True(ProjectApplyVerification.MatchesOfflinePolicy(request, apipaBeside));
        Assert.False(ProjectApplyVerification.MatchesOfflinePolicy(request, Mixed));
    }
}
