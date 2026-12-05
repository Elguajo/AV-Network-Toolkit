using System;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NetworkProfileManager.Models;

namespace NetworkProfileManager.Services;

internal sealed class ApplyObservationException : IOException { }

// Explicit profile preparation/verification/recovery only; no startup monitor or probe.
internal sealed class WindowsProjectApplyObservation : IDisposable
{
    private readonly WindowsApplyObservationProcess _process = new(CreateReaderScript(AdapterListScript, SnapshotScript));

    internal static WindowsProjectApplyObservation Shared => OrdinaryProcess.Instance;

    private static class OrdinaryProcess
    {
        internal static readonly WindowsProjectApplyObservation Instance = new();
        static OrdinaryProcess() => AppDomain.CurrentDomain.ProcessExit += (_, _) => Instance.Dispose();
    }

    internal async Task<ImmutableArray<ApplyAdapterIdentity>> EnumerateAsync(CancellationToken cancellation)
        => ProjectApplyWire.Parse<ImmutableArray<ApplyAdapterIdentity>>(
            (await _process.QueryAsync("adapters", snapshot: false, warmUp: false, cancellation).ConfigureAwait(false))!);

    internal async Task<ApplyAdapterIdentity> ResolveAsync(Guid id, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        if (id == Guid.Empty) throw new InvalidOperationException("Invalid adapter.");
        var identity = await Task.Run(() => WindowsAdapterVisibility.ReadIdentity(id), cancellation).ConfigureAwait(false);
        cancellation.ThrowIfCancellationRequested();
        return identity ?? (await EnumerateAsync(cancellation).ConfigureAwait(false)).Single(adapter => adapter.Id == id);
    }

    internal async Task<ApplyAdapterSnapshot> ReadAsync(ApplyAdapterIdentity identity, CancellationToken cancellation)
        => ProjectApplyWire.Parse<ApplyAdapterSnapshot>((await SnapshotAsync(identity, false, cancellation).ConfigureAwait(false))!);

    internal async Task WarmUpAsync(Guid id, CancellationToken cancellation)
    {
        var identity = await ResolveAsync(id, cancellation).ConfigureAwait(false);
        await SnapshotAsync(identity, true, cancellation).ConfigureAwait(false);
    }

    private Task<string?> SnapshotAsync(ApplyAdapterIdentity identity, bool warmUp, CancellationToken cancellation)
    {
        if (identity.Id == Guid.Empty || identity.InterfaceIndex <= 0) throw new InvalidOperationException("Invalid adapter.");
        return _process.QueryAsync("snapshot " + identity.InterfaceIndex.ToString(CultureInfo.InvariantCulture),
            snapshot: true, warmUp, cancellation);
    }

    private const string AdapterListScript = """
            $items = @(Get-NetAdapter -IncludeHidden | Sort-Object InterfaceIndex | ForEach-Object {
              @{ Id=([guid]$_.InterfaceGuid).ToString(); InterfaceIndex=[int]$_.InterfaceIndex; Alias=$_.Name; PhysicalAddress=$_.MacAddress }
            })
            ConvertTo-Json -InputObject $items -Depth 4 -Compress
            """;

    internal const string SnapshotScript = """
        $nic = @(Get-NetAdapter -IncludeHidden | Where-Object InterfaceIndex -eq $idx)
        if ($nic.Count -ne 1) { throw 'Adapter unavailable' }
        $nic = $nic[0]
        $guid = [guid]$nic.InterfaceGuid
        $iface = @(Get-NetIPInterface -AddressFamily IPv4 | Where-Object InterfaceIndex -eq $idx)
        if ($iface.Count -ne 1) { throw 'Ambiguous interface' }
        $dhcp = $iface[0].Dhcp.ToString() -eq 'Enabled'
        $keyPath = 'HKLM:\SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces\' + $guid.ToString('B')
        $reg = Get-ItemProperty -LiteralPath $keyPath
        $complete = ($reg.EnableDHCP -eq [int]$dhcp)
        $global = Get-ItemProperty -LiteralPath 'HKLM:\SYSTEM\CurrentControlSet\Services\Tcpip\Parameters'
        if ([string]$global.NameServer) { $complete = $false }
        $rawDns = @(([string]$reg.NameServer -split '[,;\s]+') | Where-Object { $_ })
        $dns = @(Get-DnsClientServerAddress -AddressFamily IPv4 | Where-Object InterfaceIndex -eq $idx | ForEach-Object { $_.ServerAddresses })
        $source = 'automatic'
        $client = @(Get-DnsClient | Where-Object InterfaceIndex -eq $idx)
        if ($client.Count -ne 1) { throw 'Unknown DNS registration' }
        $registration = 'primary'
        if ($client[0].UseSuffixWhenRegistering) { $registration = 'both' }
        if (-not $client[0].RegisterThisConnectionsAddress) {
          $registration = 'none'
          if ($client[0].UseSuffixWhenRegistering) { $complete = $false }
        }
        if ($rawDns.Count -gt 0) {
          $source = 'static'
          if (($rawDns -join ',') -cne ($dns -join ',')) { $complete = $false }
        }
        foreach ($p in @('HKLM:\SOFTWARE\Policies\Microsoft\Windows NT\DNSClient',
            'HKLM:\SOFTWARE\Policies\Microsoft\Windows\DNSClient',
            'HKLM:\SYSTEM\CurrentControlSet\Services\Dnscache\Parameters\DnsPolicyConfig',
            'HKLM:\SOFTWARE\Microsoft\PolicyManager\current\device\ADMX_DnsClient')) {
          if (Test-Path -LiteralPath $p) {
            $policyKey = Get-Item -LiteralPath $p
            if ($policyKey.ValueCount -gt 0 -or $policyKey.SubKeyCount -gt 0) { $complete = $false }
          }
        }
        if (@(Get-DnsClientNrptPolicy -Effective).Count -gt 0) { $complete = $false }
        if ($dhcp -and @($reg.IPAddress | Where-Object { $_ -and $_ -ne '0.0.0.0' }).Count -gt 0) { $complete = $false }
        $addresses = @()
        $persistent = @()
        foreach ($store in @('ActiveStore','PersistentStore')) {
          # A filtered CIM query throws ObjectNotFound for a normally empty
          # PersistentStore (e.g. DHCP). Enumerate, then filter without suppressing errors.
          $list = @(Get-NetIPAddress -PolicyStore $store | Where-Object { $_.AddressFamily -eq 'IPv4' -and $_.InterfaceIndex -eq $idx })
          $out = @($list | Sort-Object IPAddress,PrefixLength | ForEach-Object {
            if ($_.SkipAsSource -or $_.Type.ToString() -ne 'Unicast') { $complete = $false }
            $fallback = $store -eq 'ActiveStore' -and $_.IPAddress -like '169.254.*' -and $_.PrefixLength -eq 16 -and
              [string]$_.PrefixOrigin -eq 'WellKnown' -and [string]$_.SuffixOrigin -eq 'Link'
            if (-not $fallback -and $_.PrefixOrigin.ToString() -ne $_.SuffixOrigin.ToString()) { $complete = $false }
            if ($_.PrefixOrigin.ToString() -eq 'Manual' -and
                ($_.ValidLifetime.TotalSeconds -lt [uint32]::MaxValue -or $_.PreferredLifetime.TotalSeconds -lt [uint32]::MaxValue)) { $complete = $false }
            @{ Address=$_.IPAddress; PrefixLength=[int]$_.PrefixLength;
               Origin=$_.PrefixOrigin.ToString().ToLowerInvariant(); State=$_.AddressState.ToString().ToLowerInvariant() }
          })
          if ($store -eq 'ActiveStore') { $addresses=$out } else { $persistent=$out }
        }
        $routes = @()
        foreach ($store in @('ActiveStore','PersistentStore')) {
          $label = 'active'; if ($store -eq 'PersistentStore') { $label='persistent' }
          $routes += @(Get-NetRoute -PolicyStore $store | Where-Object { $_.AddressFamily -eq 'IPv4' -and $_.InterfaceIndex -eq $idx } |
            Sort-Object DestinationPrefix,NextHop,RouteMetric | ForEach-Object {
              $origin = ([string]$_.Protocol).ToLowerInvariant()
              if (-not $origin) {
                $origin = 'unknown'
                if ($store -eq 'PersistentStore') { $origin = 'persistent' } else { $complete = $false }
              }
              @{ Destination=$_.DestinationPrefix; NextHop=$_.NextHop; Metric=[int]$_.RouteMetric;
                 Store=$label; Origin=$origin }
            })
        }
        if (-not $dhcp -and $rawDns.Count -eq 0 -and $dns.Count -eq 0) { $source = 'none' }
        @{ Identity=@{ Id=$guid.ToString(); InterfaceIndex=[int]$nic.InterfaceIndex;
             Alias=$nic.Name; PhysicalAddress=$nic.MacAddress }; Dhcp=$dhcp; Addresses=@($addresses);
           PersistentAddresses=@($persistent); DnsSource=$source; DnsServers=@($dns); Routes=@($routes);
           ClassificationComplete=[bool]$complete; DnsRegistration=$registration;
           Dad=$(if ($null -ne $iface[0].DadTransmits -and [string]$iface[0].ConnectionState -in @('Connected','Disconnected')) {
             @{ Transmits=[int]$iface[0].DadTransmits; Connected=([string]$iface[0].ConnectionState -eq 'Connected') }
           } else { $null }) } | ConvertTo-Json -Depth 8 -Compress
        """;

    internal static string CreateReaderScript(string adapters, string snapshot) => $$"""
        $ErrorActionPreference = 'Stop'
        $WarningPreference = 'SilentlyContinue'
        $ProgressPreference = 'SilentlyContinue'
        $env:PSModulePath = [IO.Path]::Combine($PSHOME, 'Modules')
        function Read-ProfileAdapterList {
        {{adapters}}
        }
        function Read-ProfileSnapshot([int]$idx) {
        {{snapshot}}
        }
        $writer = [IO.BinaryWriter]::new([Console]::OpenStandardOutput())
        while ($null -ne ($request = [Console]::ReadLine())) {
          try {
            if ($request -ceq 'adapters') { $json = Read-ProfileAdapterList }
            elseif ($request -cmatch '\Asnapshot ([1-9][0-9]{0,9})\z') { $json = Read-ProfileSnapshot ([int]$Matches[1]) }
            else { break }
            if ($json -isnot [string]) { throw 'Invalid response' }
            $bytes = [Text.Encoding]::UTF8.GetBytes($json)
            if ($bytes.Length -gt {{ProjectApplyWire.MaxBytes}}) { throw 'Response too large' }
            $writer.Write([int]$bytes.Length)
            $writer.Write([byte[]]$bytes)
          } catch {
            $writer.Write([int]0)
          }
          $writer.Flush()
        }
        """;

    public void Dispose() => _process.Dispose();
}
