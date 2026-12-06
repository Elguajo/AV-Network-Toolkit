using NetworkProfileManager.Models;
using NetworkProfileManager.Services;
using NetworkProfileManager.ViewModels;

namespace NetworkProfileManager.Tests;

// ADR-085 / UI-PROFILE-PAGE-01: "Test connection" asks the Network tests page for one adapter.
public class TestConnectionRequestTests
{
    private static DiagnosticAdapter OneSource(Guid id) => AdapterDiagnosticsTests.Adapter(id)
        with { Addresses = [new("192.0.2.7", 24, "Preferred", false), new("192.0.2.9", 24, "Tentative", false)] };

    [Fact]
    public async Task RequestedAdapterWithOneSourceIsReadyExceptDestination()
    {
        var fake = new DiagnosticFake { Adapters = [OneSource(AdapterDiagnosticsTests.Ethernet), AdapterDiagnosticsTests.Adapter(AdapterDiagnosticsTests.Wifi, "wifi")] };
        using var vm = new AdapterDiagnosticsViewModel(fake, new(fake));
        Assert.True(vm.RequestAdapter(AdapterDiagnosticsTests.Ethernet));
        await vm.RefreshAsync();
        Assert.Equal(AdapterDiagnosticsTests.Ethernet, vm.SelectedAdapter!.Id);
        Assert.Equal("192.0.2.7", vm.Source);
        Assert.Equal("", vm.Target); Assert.False(vm.CanPing);
        Assert.Equal(0, fake.Sends); Assert.Equal(0, fake.Resolves);
    }

    [Fact]
    public async Task SeveralSourcesStayExplicit()
    {
        var fake = new DiagnosticFake();
        using var vm = new AdapterDiagnosticsViewModel(fake, new(fake));
        vm.RequestAdapter(AdapterDiagnosticsTests.Ethernet); await vm.RefreshAsync();
        Assert.Equal(AdapterDiagnosticsTests.Ethernet, vm.SelectedAdapter!.Id);
        Assert.Equal(2, vm.Sources.Count); Assert.Null(vm.Source);
    }

    [Fact]
    public async Task UnknownAdapterSelectsNothing()
    {
        var fake = new DiagnosticFake();
        using var vm = new AdapterDiagnosticsViewModel(fake, new(fake));
        vm.RequestAdapter(Guid.Parse("10000000-0000-0000-0000-000000000099")); await vm.RefreshAsync();
        Assert.Null(vm.SelectedAdapter); Assert.Null(vm.Source);
    }

    [Fact]
    public async Task RequestReplacesEarlierSelectionAndLaterChoicesStayTheUsers()
    {
        var fake = new DiagnosticFake { Adapters = [OneSource(AdapterDiagnosticsTests.Ethernet), OneSource(AdapterDiagnosticsTests.Wifi) with { Index = 8 }] };
        using var vm = new AdapterDiagnosticsViewModel(fake, new(fake));
        await vm.RefreshAsync(); vm.SelectedAdapter = vm.Adapters[1]; Assert.Null(vm.Source);
        vm.RequestAdapter(AdapterDiagnosticsTests.Ethernet); await vm.RefreshAsync();
        Assert.Equal(AdapterDiagnosticsTests.Ethernet, vm.SelectedAdapter!.Id); Assert.Equal("192.0.2.7", vm.Source);
        // Switching adapters by hand does not carry the automatic source choice over.
        vm.SelectedAdapter = vm.Adapters[1]; Assert.Null(vm.Source);
        // An ordinary refresh does not choose a source either.
        vm.SelectedAdapter = vm.Adapters[0]; await vm.RefreshAsync();
        Assert.Equal(AdapterDiagnosticsTests.Ethernet, vm.SelectedAdapter!.Id); Assert.Null(vm.Source);
    }

    [Fact]
    public async Task RequestDuringReadAppliesWhenTheReadFinishes()
    {
        var platform = new DiagnosticFake();
        var reader = new GatedReader([OneSource(AdapterDiagnosticsTests.Ethernet)]);
        using var vm = new AdapterDiagnosticsViewModel(reader, new(platform));
        var read = vm.RefreshAsync(); Assert.False(vm.CanSelect);
        Assert.True(vm.RequestAdapter(AdapterDiagnosticsTests.Ethernet));
        reader.Gate.SetResult(); await read;
        Assert.Equal(AdapterDiagnosticsTests.Ethernet, vm.SelectedAdapter!.Id); Assert.Equal("192.0.2.7", vm.Source);
    }

    [Fact]
    public async Task RunningTestIsNotRetargeted()
    {
        var fake = new DiagnosticFake { Gate = new(TaskCreationOptions.RunContinuationsAsynchronously),
            Adapters = [AdapterDiagnosticsTests.Adapter(), OneSource(AdapterDiagnosticsTests.Wifi) with { Index = 8 }] };
        using var vm = new AdapterDiagnosticsViewModel(fake, new(fake));
        await vm.RefreshAsync(); vm.SelectedAdapter = vm.Adapters[0]; vm.Source = "192.0.2.7"; vm.Target = "192.0.2.229";
        var run = vm.PingAsync(); await fake.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.False(vm.RequestAdapter(AdapterDiagnosticsTests.Wifi));
        fake.Gate.SetResult(new(0, "192.0.2.229", 2)); await run;
        await vm.RefreshAsync();
        Assert.Equal(AdapterDiagnosticsTests.Ethernet, vm.SelectedAdapter!.Id); Assert.Equal(1, fake.Sends);
    }

    private sealed class GatedReader(IReadOnlyList<DiagnosticAdapter> adapters) : IAdapterDiagnostics
    {
        internal readonly TaskCompletionSource Gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public async Task<IReadOnlyList<DiagnosticAdapter>> ReadAsync(CancellationToken token)
        { await Gate.Task.WaitAsync(token); return adapters; }
    }
}
