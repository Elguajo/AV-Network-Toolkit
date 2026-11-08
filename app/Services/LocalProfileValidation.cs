using System;
using System.Net;
using NetworkProfileManager.Helpers;
using NetworkProfileManager.Models;

namespace NetworkProfileManager.Services;

// UI field feedback shares apply's host/subnet rules. The full typed intent
// remains the final validity check; this never reads or changes an adapter.
internal static class LocalProfileValidation
{
    internal static bool IsValid(IpProfile profile)
    {
        try { _ = LocalProfileApplyService.Intent(profile); return true; }
        catch (LocalApplyBlockedException) { return false; }
        catch (ProjectValidationException) { return false; }
        catch (InvalidOperationException) { return false; }
    }

    internal static string Error(IpProfile profile, string field)
    {
        if (profile.IsDhcp) return "";
        var prefix = IpFormat.PrefixLength(profile.SubnetMask);
        var validPrefix = prefix is >= 1 and <= 30;
        var validIp = ProjectApplyPolicy.Usable(profile.IpAddress);
        return field switch
        {
            nameof(IpProfile.IpAddress) => !validIp ? Loc.Get("Validation.InvalidIp", "Invalid IP address.")
                : validPrefix && !ProjectApplyPolicy.HostInSubnet(profile.IpAddress, profile.IpAddress, prefix!.Value)
                    ? Loc.Get("Validation.HostAddress") : "",
            nameof(IpProfile.SubnetMask) => !validPrefix
                || !IPAddress.TryParse(profile.SubnetMask, out var mask) || mask.ToString() != profile.SubnetMask
                    ? Loc.Get("Validation.ApplySubnet") : "",
            nameof(IpProfile.Gateway) => string.IsNullOrWhiteSpace(profile.Gateway) ? ""
                : !ProjectApplyPolicy.Usable(profile.Gateway) ? Loc.Get("Validation.InvalidGateway")
                : validIp && validPrefix && (profile.Gateway == profile.IpAddress
                    || !ProjectApplyPolicy.HostInSubnet(profile.Gateway, profile.IpAddress, prefix!.Value))
                    ? Loc.Get("Validation.GatewaySubnet") : "",
            nameof(IpProfile.PrimaryDns) => DnsError(profile.PrimaryDns, profile.SecondaryDns, secondary: false),
            nameof(IpProfile.SecondaryDns) => DnsError(profile.PrimaryDns, profile.SecondaryDns, secondary: true),
            _ => ""
        };
    }

    internal static string DnsError(string primary, string secondaryDns, bool secondary)
    {
        var value = secondary ? secondaryDns : primary;
        if (!string.IsNullOrWhiteSpace(value) && !ProjectApplyPolicy.Usable(value)) return Loc.Get("Validation.InvalidDns");
        if (!secondary && string.IsNullOrWhiteSpace(primary) && !string.IsNullOrWhiteSpace(secondaryDns))
            return Loc.Get("Validation.PrimaryDnsRequired");
        if (secondary && !string.IsNullOrWhiteSpace(primary) && primary == secondaryDns)
            return Loc.Get("Validation.DuplicateDns");
        return "";
    }
}
