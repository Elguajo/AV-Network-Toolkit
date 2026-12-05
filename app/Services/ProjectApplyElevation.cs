using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;
using NetworkProfileManager.Helpers;
using NetworkProfileManager.Models;

namespace NetworkProfileManager.Services;

internal sealed record ApplyWorkerMessage(string Kind, string Stage, ApplyExecutionResult? Result = null);

internal static class ProjectApplyElevation
{
    internal const string WorkerSwitch = "--project-apply";

    internal static async Task<ApplyExecutionResult> ExecuteAsync(ProjectApplyRequest request, CancellationToken cancellation)
    {
        try { ProjectApplyWire.ValidateRequest(request, DateTimeOffset.UtcNow); }
        catch (ApplyRequestExpiredException) { return new(ApplyExecutionStatus.Failed, false, "Expired"); }
        cancellation.ThrowIfCancellationRequested();
        return await ElevatedApplySession.Shared.ExecuteAsync(request, cancellation);
    }

    // Creates the user-only pipe and starts the hidden worker through UAC (Win32 1223 on refusal).
    internal static IElevatedWorkerChannel StartWorker()
    {
        using var identity = WindowsIdentity.GetCurrent();
        var sid = identity.User ?? throw new IOException("Identity unavailable.");
        var name = "AVNetworkToolkit_" + Guid.NewGuid().ToString("N");
        var pipe = NamedPipeServerStreamAcl.Create(name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous | PipeOptions.FirstPipeInstance, 4096, 4096, CreatePipeSecurity(sid));
        try
        {
            var psi = CreateStartInfo(Environment.ProcessPath ?? throw new IOException("Executable unavailable."), name, Environment.ProcessId);
            return new WorkerChannel(pipe, Process.Start(psi) ?? throw new IOException("Elevation unavailable."));
        }
        catch { pipe.Dispose(); throw; }
    }

    private sealed class WorkerChannel(NamedPipeServerStream pipe, Process process) : IElevatedWorkerChannel
    {
        public Stream Pipe => pipe;
        public bool IsAlive
        {
            get { try { return pipe.IsConnected && !process.HasExited; } catch { return false; } }
        }
        public async Task ConnectAsync(CancellationToken cancellation)
        {
            var connection = pipe.WaitForConnectionAsync(cancellation);
            var exit = process.WaitForExitAsync(cancellation);
            if (await Task.WhenAny(connection, exit) != connection) throw new IOException("Worker exited.");
            await connection;
            if (!GetNamedPipeClientProcessId(pipe.SafePipeHandle, out var client) || client != process.Id
                || process.HasExited || !SameExecutable(process)) throw new IOException("Peer rejected.");
        }
        public async Task<bool> CloseAndWaitAsync(TimeSpan grace)
        {
            pipe.Dispose();
            using var timeout = new CancellationTokenSource(grace);
            try { await process.WaitForExitAsync(timeout.Token); } catch { }
            try { return process.HasExited; } catch { return false; }
        }
        public void Dispose() { pipe.Dispose(); process.Dispose(); }
    }

    internal static PipeSecurity CreatePipeSecurity(SecurityIdentifier sid)
    {
        var security = new PipeSecurity();
        security.SetAccessRuleProtection(true, false);
        security.SetOwner(sid);
        security.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid, null), PipeAccessRights.FullControl, AccessControlType.Deny));
        security.AddAccessRule(new PipeAccessRule(sid, PipeAccessRights.FullControl, AccessControlType.Allow));
        return security;
    }
    internal static ProcessStartInfo CreateStartInfo(string executable, string name, int parentId)
    {
        var psi = new ProcessStartInfo(executable)
        { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden };
        psi.ArgumentList.Add(WorkerSwitch);
        psi.ArgumentList.Add(name);
        psi.ArgumentList.Add(parentId.ToString(CultureInfo.InvariantCulture));
        return psi;
    }
    internal static bool ValidResult(ApplyExecutionResult result)
    {
        // Expired is a known pre-command refusal, never a partial or successful result.
        if (result.Stage == "Expired") return result.Status == ApplyExecutionStatus.Failed && !result.MayHaveChanged;
        return result.Status is ApplyExecutionStatus.Finished or ApplyExecutionStatus.Failed or ApplyExecutionStatus.Cancelled
        && result.Stage is "Validation" or "OperationActive" or "PreStateChanged" or "AdapterChanged" or "Address" or "DnsPrimary" or "DnsSecondary" or "CommandsFinished" or "DadVerification" or "AddressConflict"
        && (result.Status != ApplyExecutionStatus.Finished || result.MayHaveChanged && result.Stage == "CommandsFinished");
    }

    internal static async Task<int> RunWorkerAsync(string name, string parentPid)
    {
        if (!ElevationHelper.IsElevated || !name.StartsWith("AVNetworkToolkit_", StringComparison.Ordinal)
            || !Guid.TryParseExact(name.Substring("AVNetworkToolkit_".Length), "N", out _)
            || !int.TryParse(parentPid, NumberStyles.None, CultureInfo.InvariantCulture, out var parentId) || parentId <= 0) return 1;
        try
        {
            using var parent = Process.GetProcessById(parentId);
            if (parent.HasExited || !SameExecutable(parent)) return 1;
            using var pipe = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.Asynchronous,
                TokenImpersonationLevel.Identification);
            using (var connect = new CancellationTokenSource(TimeSpan.FromMinutes(3)))
                await pipe.ConnectAsync(30_000, connect.Token);
            if (!GetNamedPipeServerProcessId(pipe.SafePipeHandle, out var server) || server != parentId || parent.HasExited) return 1;
            using var reader = new WindowsProjectApplyObservation();
            return await ServeAsync(pipe, (request, boundary) => ProjectApplyWorker.ExecuteAsync(request, reader.ReadAsync,
                RunNetshAsync, boundary, disableDhcpPolicy: DisableStoredDhcpAsync), parent.WaitForExitAsync());
        }
        catch { return 1; }
    }

    // ADR-077: serve one confirmed request at a time until the application closes the
    // pipe or exits. Each request is validated again inside ProjectApplyWorker.
    internal static async Task<int> ServeAsync(Stream pipe,
        Func<ProjectApplyRequest, Func<string, Task<bool>>, Task<ApplyExecutionResult>> execute,
        Task parentExit, TimeSpan? requestLimit = null)
    {
        using var stop = new CancellationTokenSource();
        _ = parentExit.ContinueWith(_ => { try { stop.Cancel(); } catch (ObjectDisposedException) { } },
            CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        while (true)
        {
            ProjectApplyRequest request;
            // Pipe closed or application gone while idle; malformed frames still fail below.
            try { request = await ProjectApplyWire.ReadAsync<ProjectApplyRequest>(pipe, stop.Token); }
            catch (Exception e) when (e is IOException or OperationCanceledException) { return 0; }
            if (parentExit.IsCompleted) return 1;
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
            timeout.CancelAfter(requestLimit ?? TimeSpan.FromMinutes(3));
            var result = await execute(request, async stage =>
            {
                await ProjectApplyWire.WriteAsync(pipe, new ApplyWorkerMessage("ready", stage), timeout.Token);
                return await ProjectApplyWire.ReadAsync<bool>(pipe, timeout.Token);
            });
            await ProjectApplyWire.WriteAsync(pipe, new ApplyWorkerMessage("result", "Finished", result), timeout.Token);
        }
    }

    // Windows keeps EnableDHCP=1 after a static `netsh set address` while the cable is
    // unplugged; netsh, Set-NetIPInterface and WMI EnableStatic all leave it on. Writing
    // the adapter's own stored flag is what other switchers do for offline adapters and
    // was verified on the owner's machine (docs/testing/PRESET_SWITCH_REVIEW.md).
    internal static string InterfaceKeyPath(Guid adapter) =>
        @"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces\" + adapter.ToString("B");

    private static Task DisableStoredDhcpAsync(ApplyAdapterIdentity identity, CancellationToken _)
    {
        if (identity.Id == Guid.Empty) throw new IOException("Invalid adapter.");
        using var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(InterfaceKeyPath(identity.Id), writable: true)
            ?? throw new IOException("Adapter settings unavailable.");
        if (key.GetValue("EnableDHCP") is not int) throw new IOException("Unknown DHCP policy.");
        key.SetValue("EnableDHCP", 0, Microsoft.Win32.RegistryValueKind.DWord);
        return Task.CompletedTask;
    }

    // Process.MainModule needs PROCESS_VM_READ, which a medium-integrity parent can
    // never obtain on its elevated worker, so the old check rejected every UAC apply.
    // PROCESS_QUERY_LIMITED_INFORMATION is granted across integrity levels for the
    // same user and is all QueryFullProcessImageName requires.
    private static bool SameExecutable(Process other) => SameExecutable(other.Id, Environment.ProcessPath);

    internal static bool SameExecutable(int processId, string? expectedPath)
    {
        if (string.IsNullOrEmpty(expectedPath) || ImagePath(processId) is not string actual) return false;
        try { return string.Equals(Path.GetFullPath(actual), Path.GetFullPath(expectedPath), StringComparison.OrdinalIgnoreCase); }
        catch { return false; }
    }

    internal static string? ImagePath(int processId)
    {
        const uint ProcessQueryLimitedInformation = 0x1000;
        var handle = OpenProcess(ProcessQueryLimitedInformation, false, processId);
        if (handle == IntPtr.Zero) return null;
        try
        {
            var buffer = new char[32768];
            int length = buffer.Length;
            return QueryFullProcessImageName(handle, 0, buffer, ref length) && length > 0 ? new string(buffer, 0, length) : null;
        }
        finally { CloseHandle(handle); }
    }
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint access, bool inherit, int processId);
    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode, EntryPoint = "QueryFullProcessImageNameW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool QueryFullProcessImageName(IntPtr process, int flags, [Out] char[] path, ref int size);
    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(IntPtr handle);
    private static async Task RunNetshAsync(System.Collections.Generic.IReadOnlyList<string> args, CancellationToken cancellation)
    {
        var psi = new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "netsh.exe"))
        { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var arg in args) psi.ArgumentList.Add(arg);
        using var process = Process.Start(psi) ?? throw new IOException("Command unavailable.");
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        try
        {
            await process.WaitForExitAsync(timeout.Token);
            await Task.WhenAll(stdout, stderr);
            if (process.ExitCode != 0) throw new IOException("Command failed.");
        }
        catch { try { process.Kill(true); await process.WaitForExitAsync(); } catch { } throw; }
    }
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetNamedPipeClientProcessId(SafePipeHandle pipe, out uint processId);
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetNamedPipeServerProcessId(SafePipeHandle pipe, out uint processId);
}

internal sealed class WindowsProjectApplyBoundary : IProjectApplyBoundary
{
    private readonly WindowsProjectApplyObservation _observation = WindowsProjectApplyObservation.Shared;
    public Task<ApplyAdapterSnapshot> ReadAsync(ApplyAdapterIdentity identity, CancellationToken cancellation) => _observation.ReadAsync(identity, cancellation);
    public void ValidateSupported(ApplyAdapterSnapshot snapshot, ApplyIntent desired, bool recovery)
        => ProjectApplyPolicy.ValidateTransition(snapshot, desired, recovery);
    public Task<ApplyExecutionResult> ExecuteAsync(ProjectApplyRequest request, CancellationToken cancellation) => ProjectApplyElevation.ExecuteAsync(request, cancellation);
}
