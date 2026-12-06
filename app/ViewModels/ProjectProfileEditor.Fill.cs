using System.Globalization;
using NetworkProfileManager.Helpers;
using NetworkProfileManager.Models;

namespace NetworkProfileManager.ViewModels;

// ADR-085 step 3: the shortcuts that used to live in Manual network settings. They only fill the
// form; nothing is applied or kept until the user chooses Apply once or Keep profile.
public sealed partial class ProjectProfileEditor
{
    /// <summary>Fills mode, address, prefix and gateway from a vendor preset; the preset name fills an empty Name.</summary>
    public void ApplyPreset(VendorPreset preset)
    {
        if (string.IsNullOrWhiteSpace(Name)) Name = preset.Name;
        if (preset.IsDhcp) { Mode = "dhcp"; return; }
        Mode = "static";
        Address = preset.IpAddress;
        if (IpFormat.PrefixLength(preset.SubnetMask) is int prefix) Prefix = prefix.ToString(CultureInfo.InvariantCulture);
        Gateway = preset.Gateway;
    }

    /// <summary>
    /// Fills a static address and prefix from text such as "192.0.2.20/24" (prefix 1 to 30).
    /// Other text changes nothing and returns false.
    /// </summary>
    public bool PasteAddressAndPrefix(string? text)
    {
        if (text == null || !Ipv4Entry.TryReadCidr(text, out var address, out var mask)
            || IpFormat.PrefixLength(mask) is not int prefix) return false;
        Mode = "static";
        Address = address;
        Prefix = prefix.ToString(CultureInfo.InvariantCulture);
        return true;
    }

    /// <summary>A new static profile for an address the IP Scanner found, on the adapter's current prefix (24 when unknown).</summary>
    internal static ProjectProfileEditor ForScannedAddress(string address, string? currentMask)
    {
        int prefix = IpFormat.PrefixLength(currentMask) is int known and >= 1 and <= 30 ? known : 24;
        return new ProjectProfileEditor
        {
            Mode = "static", Address = address.Trim(), Prefix = prefix.ToString(CultureInfo.InvariantCulture)
        };
    }
}
