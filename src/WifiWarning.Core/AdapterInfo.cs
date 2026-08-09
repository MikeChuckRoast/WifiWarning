namespace WifiWarning.Core;

/// <summary>
/// Administrative state of an adapter — whether it is enabled in Network Connections.
/// Mirrors MIB_IF_ROW2.AdminStatus (IF_ADMIN_STATUS).
/// </summary>
public enum AdapterAdminStatus
{
    Up = 1,
    Down = 2,
    Testing = 3,
}

/// <summary>
/// Whether the adapter currently has a live link. Mirrors MIB_IF_ROW2.OperStatus (IF_OPER_STATUS).
/// An adapter can be <see cref="AdapterAdminStatus.Up"/> (enabled) while operationally Down
/// (enabled but not associated with an access point / cable unplugged). That distinction is the
/// whole reason we read the interface table directly instead of using NetworkInterface.
/// </summary>
public enum AdapterOperStatus
{
    Up = 1,
    Down = 2,
    Testing = 3,
    Unknown = 4,
    Dormant = 5,
    NotPresent = 6,
    LowerLayerDown = 7,
}

/// <summary>Broad physical media category, narrowed from the IANA ifType values we care about.</summary>
public enum AdapterMedia
{
    Other,
    Ethernet,
    Wireless80211,
    Loopback,
    Tunnel,
    Ppp,
}

/// <summary>
/// A snapshot of one network interface. Immutable and free of platform types so that
/// <see cref="AdapterEvaluator"/> can be exercised without touching real hardware.
/// </summary>
public sealed record AdapterInfo
{
    /// <summary>Friendly name as shown in Network Connections, e.g. "Wi-Fi".</summary>
    public required string Name { get; init; }

    /// <summary>Hardware description, e.g. "Intel(R) Wi-Fi 6 AX201 160MHz".</summary>
    public required string Description { get; init; }

    public required AdapterMedia Media { get; init; }

    public required AdapterAdminStatus AdminStatus { get; init; }

    public required AdapterOperStatus OperStatus { get; init; }

    /// <summary>True when a default route (0.0.0.0/0 or ::/0) is bound to this interface.</summary>
    public required bool HasDefaultGateway { get; init; }

    /// <summary>
    /// True when Windows reports the interface as backed by real hardware with a physical
    /// connector. Hyper-V switches, WSL, VPN and TAP adapters report false, which makes this
    /// our most reliable virtual-adapter filter.
    /// </summary>
    public required bool IsPhysical { get; init; }

    /// <summary>NET_LUID, the stable handle used to enable/disable the adapter.</summary>
    public required ulong Luid { get; init; }

    public bool IsWireless => Media == AdapterMedia.Wireless80211;

    /// <summary>Enabled in Network Connections — the condition the user wants to be reminded about.</summary>
    public bool IsEnabled => AdminStatus == AdapterAdminStatus.Up;
}
