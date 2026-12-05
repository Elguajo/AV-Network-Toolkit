using System;
using System.Globalization;
using NetworkProfileManager.Helpers;
using NetworkProfileManager.Models;
using NetworkProfileManager.ViewModels;

namespace NetworkProfileManager.Services;

/// <summary>
/// ADR-081: one place that turns the old local profile shape (legacy import files) and the
/// manual-settings draft into a project profile. Same meaning as LocalProfileApplyService.Intent:
/// DHCP gets automatic DNS, an empty gateway means no gateway, empty DNS leaves DNS unchanged.
/// </summary>
internal static class ProjectProfileConversion
{
    internal static ProjectProfileEditor ToEditor(IpProfile source)
    {
        var editor = new ProjectProfileEditor { Name = source.Name ?? "" };
        if (source.IsDhcp) { editor.Mode = "dhcp"; return editor; }
        editor.Mode = "static";
        editor.Address = (source.IpAddress ?? "").Trim();
        editor.Prefix = IpFormat.PrefixLength(source.SubnetMask) is int prefix
            ? prefix.ToString(CultureInfo.InvariantCulture) : "";
        editor.Gateway = (source.Gateway ?? "").Trim();
        bool hasDns = !string.IsNullOrWhiteSpace(source.PrimaryDns) || !string.IsNullOrWhiteSpace(source.SecondaryDns);
        editor.DnsMode = hasDns ? "static" : "leave-unchanged";
        editor.Dns1 = (source.PrimaryDns ?? "").Trim();
        editor.Dns2 = (source.SecondaryDns ?? "").Trim();
        return editor;
    }

    /// <summary>A validated project profile, or null when the entry cannot be represented or applied.</summary>
    internal static ProjectProfile? TryFromIpProfile(IpProfile? source)
    {
        if (source == null || string.IsNullOrWhiteSpace(source.Name)) return null;
        try
        {
            var profile = ToEditor(source).Build();
            // Same final check apply runs (prefix 1-30, usable DNS), so import never keeps a profile apply would refuse.
            ProjectApplyPolicy.ValidateIntent(ProjectApplyPolicy.FromProfile(profile));
            return profile;
        }
        catch (Exception error) when (error is ProjectValidationException or InvalidOperationException
            or FormatException or OverflowException or ArgumentException)
        { return null; }
    }
}
