using System.Net;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace WifiWarning.Core.Native;

/// <summary>
/// Reads the live interface table via GetIfTable2.
///
/// The reason for going native rather than using <see cref="NetworkInterface"/> alone: only
/// MIB_IF_ROW2 exposes AdminStatus, which is what "enabled in Network Connections" actually
/// means. NetworkInterface conflates a disabled adapter with an enabled-but-disconnected one,
/// and the whole point of this app is to catch the latter.
///
/// Default-gateway information still comes from <see cref="NetworkInterface"/> — it is far
/// less painful than marshalling MIB_IPFORWARD_TABLE2, and the two sources join cleanly on
/// the interface GUID.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class IfTable2AdapterProvider : IAdapterProvider
{
    private const int ExpectedRowSize = 1352;
    private static bool _layoutVerified;

    public IReadOnlyList<AdapterInfo> GetAdapters()
    {
        VerifyLayoutOnce();

        var gateways = ReadGatewayInterfaceIds();
        var table = IntPtr.Zero;

        try
        {
            var result = NativeMethods.GetIfTable2(out table);
            if (result != NativeMethods.NO_ERROR)
            {
                throw new NetworkInformationException((int)result);
            }

            // MIB_IF_TABLE2 is { ULONG NumEntries; MIB_IF_ROW2 Table[]; } — the row array is
            // 8-byte aligned, so it starts at offset 8, not 4.
            var count = (int)(uint)Marshal.ReadInt32(table);
            var rowSize = Marshal.SizeOf<NativeMethods.MIB_IF_ROW2>();
            var adapters = new List<AdapterInfo>(count);

            for (var i = 0; i < count; i++)
            {
                var rowPtr = IntPtr.Add(table, 8 + (i * rowSize));
                var row = Marshal.PtrToStructure<NativeMethods.MIB_IF_ROW2>(rowPtr);
                adapters.Add(Map(row, gateways));
            }

            return adapters;
        }
        finally
        {
            if (table != IntPtr.Zero)
            {
                NativeMethods.FreeMibTable(table);
            }
        }
    }

    private static AdapterInfo Map(NativeMethods.MIB_IF_ROW2 row, HashSet<string> gatewayInterfaceIds)
    {
        var flags = row.InterfaceAndOperStatusFlags;
        var hardware = (flags & NativeMethods.FLAG_HARDWARE_INTERFACE) != 0;
        var connector = (flags & NativeMethods.FLAG_CONNECTOR_PRESENT) != 0;
        var filter = (flags & NativeMethods.FLAG_FILTER_INTERFACE) != 0;
        var endpoint = (flags & NativeMethods.FLAG_END_POINT_INTERFACE) != 0;

        return new AdapterInfo
        {
            Name = row.Alias ?? string.Empty,
            Description = row.Description ?? string.Empty,
            Media = MapMedia(row.Type),
            AdminStatus = MapAdmin(row.AdminStatus),
            OperStatus = MapOper(row.OperStatus),
            HasDefaultGateway = gatewayInterfaceIds.Contains(row.InterfaceGuid.ToString("B")),
            // A real NIC is hardware-backed with a physical connector. Hyper-V switches, WSL,
            // VPN and TAP adapters fail one or both; filter and endpoint interfaces are
            // never user-facing adapters.
            IsPhysical = hardware && connector && !filter && !endpoint,
            Luid = row.InterfaceLuid,
        };
    }

    private static AdapterMedia MapMedia(uint ifType) => ifType switch
    {
        NativeMethods.IF_TYPE_ETHERNET_CSMACD => AdapterMedia.Ethernet,
        NativeMethods.IF_TYPE_IEEE80211 => AdapterMedia.Wireless80211,
        NativeMethods.IF_TYPE_SOFTWARE_LOOPBACK => AdapterMedia.Loopback,
        NativeMethods.IF_TYPE_TUNNEL => AdapterMedia.Tunnel,
        NativeMethods.IF_TYPE_PPP => AdapterMedia.Ppp,
        _ => AdapterMedia.Other,
    };

    private static AdapterAdminStatus MapAdmin(uint value) =>
        Enum.IsDefined(typeof(AdapterAdminStatus), (int)value)
            ? (AdapterAdminStatus)value
            : AdapterAdminStatus.Down;

    private static AdapterOperStatus MapOper(uint value) =>
        Enum.IsDefined(typeof(AdapterOperStatus), (int)value)
            ? (AdapterOperStatus)value
            : AdapterOperStatus.Unknown;

    /// <summary>
    /// Interface GUIDs (in "{B}" form) that hold at least one real default gateway.
    /// Windows reports 0.0.0.0 / :: as a placeholder gateway on adapters that have none,
    /// so those are filtered out or every connected adapter would look like a conflict.
    /// </summary>
    private static HashSet<string> ReadGatewayInterfaceIds()
    {
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
        {
            try
            {
                var hasGateway = nic.GetIPProperties().GatewayAddresses
                    .Any(g => g.Address is not null && !IsUnspecified(g.Address));

                if (hasGateway)
                {
                    ids.Add(nic.Id);
                }
            }
            catch (NetworkInformationException)
            {
                // Interface disappeared or refuses to report properties — treat as no gateway.
            }
            catch (PlatformNotSupportedException)
            {
            }
        }

        return ids;
    }

    private static bool IsUnspecified(IPAddress address) =>
        address.Equals(IPAddress.Any) || address.Equals(IPAddress.IPv6Any);

    private static void VerifyLayoutOnce()
    {
        if (_layoutVerified)
        {
            return;
        }

        var actual = Marshal.SizeOf<NativeMethods.MIB_IF_ROW2>();
        if (actual != ExpectedRowSize)
        {
            throw new InvalidOperationException(
                $"MIB_IF_ROW2 marshalled to {actual} bytes, expected {ExpectedRowSize}. " +
                "The struct definition no longer matches netioapi.h and adapter data would be garbage.");
        }

        _layoutVerified = true;
    }
}
