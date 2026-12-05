using System;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using NetworkProfileManager.Models;

namespace NetworkProfileManager.Services;

internal static class WindowsAdapterVisibility
{
    internal static bool IsWifiDirectVirtualAdapter(string description)
    {
        // Match the Windows driver description, including the numbered instances.
        const string driver = "Microsoft Wi-Fi Direct Virtual Adapter";
        const string numberedDriver = driver + " #";
        return description.Equals(driver, StringComparison.OrdinalIgnoreCase)
            || (description.StartsWith(numberedDriver, StringComparison.OrdinalIgnoreCase)
                && int.TryParse(description.AsSpan(numberedDriver.Length), NumberStyles.None,
                    CultureInfo.InvariantCulture, out _));
    }

    internal static bool IsSystemInterface(string description, byte? flags, bool hasIpv4)
    {
        // FilterInterface is bit 1, not the ConnectorPresent or NotMediaConnected bits.
        if ((flags.GetValueOrDefault() & 0x02) != 0) return true;
        // Built-in idle WAN/debug plumbing is not a profile target. A connected RAS
        // interface with IPv4 stays visible. Never classify by the user's alias.
        return !hasIpv4 && (description.StartsWith("WAN Miniport (", StringComparison.OrdinalIgnoreCase)
            || description.Equals("Microsoft Kernel Debug Network Adapter", StringComparison.OrdinalIgnoreCase));
    }

    internal static byte? ReadFlags(Guid id) => ReadRow(id)?.Flags;

    internal static ApplyAdapterIdentity? ReadIdentity(Guid id)
    {
        var entry = ReadRow(id);
        if (entry is not { } row || row.Index is 0 or > int.MaxValue
            || row.PhysicalAddressLength is 0 or > 32) return null;
        var alias = MemoryMarshal.Cast<ushort, char>(row.Alias[..]);
        var end = alias.IndexOf('\0');
        if (end <= 0) return null;
        return new(id, (int)row.Index, new string(alias[..end]),
            BitConverter.ToString(row.PhysicalAddress[..(int)row.PhysicalAddressLength].ToArray()));
    }

    private static InterfaceRow? ReadRow(Guid id)
    {
        try
        {
            if (ConvertInterfaceGuidToLuid(ref id, out var luid) != 0) return null;
            var row = new InterfaceRow { Luid = luid };
            return GetIfEntry2(ref row) == 0 && row.Id == id ? row : null;
        }
        catch (DllNotFoundException) { return null; }
        catch (EntryPointNotFoundException) { return null; }
    }

    // MIB_IF_ROW2, netioapi.h: 8-byte alignment, WCHAR[257] aliases/descriptions,
    // 32-byte physical-address arrays. Reserve the ENTIRE native output, including
    // counters we do not read. There are no pointers; layout is identical on x86/x64.
    // https://learn.microsoft.com/windows/win32/api/netioapi/ns-netioapi-mib_if_row2
    [StructLayout(LayoutKind.Explicit, Size = 1352)]
    internal struct InterfaceRow
    {
        [FieldOffset(0)] public ulong Luid;
        [FieldOffset(8)] public uint Index;
        [FieldOffset(12)] public Guid Id;
        [FieldOffset(28)] public InterfaceAlias Alias;
        [FieldOffset(1056)] public uint PhysicalAddressLength;
        [FieldOffset(1060)] public InterfacePhysicalAddress PhysicalAddress;
        [FieldOffset(1152)] public byte Flags;
    }

    [InlineArray(257)]
    internal struct InterfaceAlias { private ushort _first; }

    [InlineArray(32)]
    internal struct InterfacePhysicalAddress { private byte _first; }

    [DllImport("iphlpapi.dll", ExactSpelling = true)]
    private static extern uint ConvertInterfaceGuidToLuid(ref Guid id, out ulong luid);
    [DllImport("iphlpapi.dll", ExactSpelling = true)]
    private static extern uint GetIfEntry2(ref InterfaceRow row);
}
