using System.Runtime.InteropServices;

namespace WifiWarning.Core.Native;

internal static class NativeMethods
{
    internal const uint NO_ERROR = 0;

    // IANA ifType values we care about (from ipifcons.h).
    internal const uint IF_TYPE_ETHERNET_CSMACD = 6;
    internal const uint IF_TYPE_PPP = 23;
    internal const uint IF_TYPE_SOFTWARE_LOOPBACK = 24;
    internal const uint IF_TYPE_IEEE80211 = 71;
    internal const uint IF_TYPE_TUNNEL = 131;

    // Bit positions within MIB_IF_ROW2.InterfaceAndOperStatusFlags.
    internal const byte FLAG_HARDWARE_INTERFACE = 0x01;
    internal const byte FLAG_FILTER_INTERFACE = 0x02;
    internal const byte FLAG_CONNECTOR_PRESENT = 0x04;
    internal const byte FLAG_END_POINT_INTERFACE = 0x80;

    [DllImport("iphlpapi.dll", ExactSpelling = true)]
    internal static extern uint GetIfTable2(out IntPtr table);

    [DllImport("iphlpapi.dll", ExactSpelling = true)]
    internal static extern void FreeMibTable(IntPtr memory);

    /// <summary>
    /// MIB_IF_ROW2 from netioapi.h. Field order and padding must match exactly — the
    /// marshalled size is 1352 bytes on x64, which <see cref="IfTable2AdapterProvider"/>
    /// asserts on first use so a layout mistake surfaces immediately rather than as
    /// silently garbled adapter data.
    /// </summary>
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    internal struct MIB_IF_ROW2
    {
        internal ulong InterfaceLuid;
        internal uint InterfaceIndex;
        internal Guid InterfaceGuid;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 257)]
        internal string? Alias;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 257)]
        internal string? Description;

        internal uint PhysicalAddressLength;

        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)]
        internal byte[]? PhysicalAddress;

        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)]
        internal byte[]? PermanentPhysicalAddress;

        internal uint Mtu;
        internal uint Type;
        internal uint TunnelType;
        internal uint MediaType;
        internal uint PhysicalMediumType;
        internal uint AccessType;
        internal uint DirectionType;

        /// <summary>Packed BOOLEAN bitfield: HardwareInterface, FilterInterface, ConnectorPresent, ...</summary>
        internal byte InterfaceAndOperStatusFlags;

        internal uint OperStatus;
        internal uint AdminStatus;
        internal uint MediaConnectState;
        internal Guid NetworkGuid;
        internal uint ConnectionType;

        internal ulong TransmitLinkSpeed;
        internal ulong ReceiveLinkSpeed;
        internal ulong InOctets;
        internal ulong InUcastPkts;
        internal ulong InNUcastPkts;
        internal ulong InDiscards;
        internal ulong InErrors;
        internal ulong InUnknownProtos;
        internal ulong InUcastOctets;
        internal ulong InMulticastOctets;
        internal ulong InBroadcastOctets;
        internal ulong OutOctets;
        internal ulong OutUcastPkts;
        internal ulong OutNUcastPkts;
        internal ulong OutDiscards;
        internal ulong OutErrors;
        internal ulong OutUcastOctets;
        internal ulong OutMulticastOctets;
        internal ulong OutBroadcastOctets;
        internal ulong OutQLen;
    }
}
