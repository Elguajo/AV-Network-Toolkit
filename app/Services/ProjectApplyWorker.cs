using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NetworkProfileManager.Models;

namespace NetworkProfileManager.Services;

// Pure privileged algorithm. Only the production composition supplies OS/process access.
internal static class ProjectApplyWorker
{
    internal static async Task<ApplyExecutionResult> ExecuteAsync(ProjectApplyRequest request,
        Func<ApplyAdapterIdentity, CancellationToken, Task<ApplyAdapterSnapshot>> read,
        Func<IReadOnlyList<string>, CancellationToken, Task> run,
        Func<string, Task<bool>> continueAtBoundary,
        Func<DateTimeOffset>? now = null,
        Func<ApplyAdapterIdentity, CancellationToken, Task>? disableDhcpPolicy = null)
    {
        now ??= () => DateTimeOffset.UtcNow;
        var changed = false;
        var stage = "Validation";
        try
        {
            ProjectApplyWire.ValidateRequest(request, now());
            using var session = new Semaphore(1, 1, "Local\\AVNetworkToolkitApply_" + request.Before.Identity.Id.ToString("N"));
            if (!session.WaitOne(0)) return new(ApplyExecutionStatus.Failed, false, "OperationActive");
            try
            {
            var initial = await read(request.Before.Identity, CancellationToken.None);
            if (!ProjectApplyCoordinator.SameConfiguration(request.Before, initial))
                return new(ApplyExecutionStatus.Failed, false, "PreStateChanged");
            var commands = ProjectApplyPolicy.Commands(request);
            for (var i = 0; i < commands.Count; i++)
            {
                stage = i == 0 ? "Address" : i == 1 ? "DnsPrimary" : "DnsSecondary";
                if (!await continueAtBoundary(stage)) return new(ApplyExecutionStatus.Cancelled, changed, stage);
                ProjectApplyWire.ValidateRequest(request, now());
                // Re-resolve stable GUID + index + alias + physical address immediately
                // before every operation. A rename also invalidates reviewed identity.
                var current = await read(request.Before.Identity, CancellationToken.None);
                if (current.Identity != request.Before.Identity)
                    return new(ApplyExecutionStatus.Failed, changed, "AdapterChanged");
                if (i == 0 && !ProjectApplyCoordinator.SameConfiguration(request.Before, current))
                    return new(ApplyExecutionStatus.Failed, false, "PreStateChanged");
                ProjectApplyWire.ValidateRequest(request, now());
                changed = true; // A command can mutate and then fail/timeout.
                await run(commands[i], CancellationToken.None);
                if (i == 0 && request.Desired.Mode == "static" && disableDhcpPolicy != null)
                {
                    // On an unplugged adapter Windows accepts `set address source=static`
                    // but keeps DHCP enabled beside the manual address (APPLY-OFFLINE-01).
                    // Only that observed, offline mixed state gets the stored DHCP flag
                    // turned off; the result must then read back as static.
                    var stored = await read(request.Before.Identity, CancellationToken.None);
                    if (stored.Identity != request.Before.Identity)
                        return new(ApplyExecutionStatus.Failed, true, "AdapterChanged");
                    if (stored.Dhcp && ProjectApplyPolicy.IsKnownOffline(stored))
                    {
                        await disableDhcpPolicy(request.Before.Identity, CancellationToken.None);
                        var settled = await read(request.Before.Identity, CancellationToken.None);
                        if (settled.Identity != request.Before.Identity)
                            return new(ApplyExecutionStatus.Failed, true, "AdapterChanged");
                        if (settled.Dhcp) return new(ApplyExecutionStatus.Failed, true, stage);
                    }
                }
                if (i == 0 && request.Desired.Mode == "link-local")
                {
                    stage = "DadVerification";
                    // Windows performs DAD during assignment. Do not change DNS
                    // or claim success while that address is tentative/unknown.
                    using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
                    var preferred = false;
                    for (var attempt = 0; attempt < 10; attempt++)
                    {
                        var observed = await read(request.Before.Identity, deadline.Token);
                        if (observed.Identity != request.Before.Identity)
                            return new(ApplyExecutionStatus.Failed, true, "AdapterChanged");
                        if (!observed.ClassificationComplete) return new(ApplyExecutionStatus.Failed, true, stage);
                        LinkLocalAddressing.RequireDad(observed);
                        var address = System.Linq.Enumerable.SingleOrDefault(observed.Addresses,
                            a => a.Address == request.Desired.Address && a.PrefixLength == 16 && a.Origin == "manual");
                        if (address?.State == "duplicate") return new(ApplyExecutionStatus.Failed, true, "AddressConflict");
                        if (address?.State == "preferred") { preferred = true; break; }
                        if (attempt < 9) await Task.Delay(TimeSpan.FromMilliseconds(500), deadline.Token);
                    }
                    if (!preferred) return new(ApplyExecutionStatus.Failed, true, stage);
                }
            }
            return new(ApplyExecutionStatus.Finished, changed, "CommandsFinished");
            }
            finally { session.Release(); }
        }
        catch (ApplyRequestExpiredException)
        { return new(ApplyExecutionStatus.Failed, changed, changed ? stage : "Expired"); }
        catch { return new(ApplyExecutionStatus.Failed, changed, stage); }
    }
}
