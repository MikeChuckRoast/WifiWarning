using WifiWarning.Core;

namespace WifiWarning.Core.Tests;

/// <summary>
/// Builders for adapter snapshots. Named after the real-world situations they represent so
/// the tests read as scenarios rather than as struct assembly.
/// </summary>
internal static class Adapters
{
    internal static AdapterInfo Ethernet(
        string name = "Ethernet",
        bool enabled = true,
        bool gateway = true,
        AdapterOperStatus oper = AdapterOperStatus.Up) => new()
    {
        Name = name,
        Description = "Realtek PCIe GbE Family Controller",
        Media = AdapterMedia.Ethernet,
        AdminStatus = enabled ? AdapterAdminStatus.Up : AdapterAdminStatus.Down,
        OperStatus = oper,
        HasDefaultGateway = gateway,
        IsPhysical = true,
        Luid = 1,
    };

    internal static AdapterInfo WiFi(
        string name = "Wi-Fi",
        bool enabled = true,
        bool gateway = false,
        AdapterOperStatus oper = AdapterOperStatus.Up) => new()
    {
        Name = name,
        Description = "Intel(R) Wi-Fi 6 AX201 160MHz",
        Media = AdapterMedia.Wireless80211,
        AdminStatus = enabled ? AdapterAdminStatus.Up : AdapterAdminStatus.Down,
        OperStatus = oper,
        HasDefaultGateway = gateway,
        IsPhysical = true,
        Luid = 2,
    };

    internal static AdapterInfo Virtual(string name = "vEthernet (Default Switch)") => new()
    {
        Name = name,
        Description = "Hyper-V Virtual Ethernet Adapter",
        Media = AdapterMedia.Ethernet,
        AdminStatus = AdapterAdminStatus.Up,
        OperStatus = AdapterOperStatus.Up,
        HasDefaultGateway = false,
        // Windows reports no physical connector for virtual switches; this is the flag that
        // does the real filtering work.
        IsPhysical = false,
        Luid = 3,
    };

    internal static AdapterInfo Loopback() => new()
    {
        Name = "Loopback Pseudo-Interface 1",
        Description = "Software Loopback Interface 1",
        Media = AdapterMedia.Loopback,
        AdminStatus = AdapterAdminStatus.Up,
        OperStatus = AdapterOperStatus.Up,
        HasDefaultGateway = false,
        IsPhysical = true,
        Luid = 4,
    };

    internal static AdapterInfo Tunnel(string name = "Teredo Tunneling Pseudo-Interface") => new()
    {
        Name = name,
        Description = "Microsoft Teredo Tunneling Adapter",
        Media = AdapterMedia.Tunnel,
        AdminStatus = AdapterAdminStatus.Up,
        OperStatus = AdapterOperStatus.Up,
        HasDefaultGateway = false,
        IsPhysical = true,
        Luid = 5,
    };

    /// <summary>
    /// The Zscaler agent's adapter as it actually appears on the timing laptop: admin-enabled
    /// permanently, never connected, and reported by Windows as having no physical connector.
    /// </summary>
    internal static AdapterInfo Zscaler() => new()
    {
        Name = "Ethernet 2",
        Description = "Zscaler Network Adapter 1.0.2.0",
        Media = AdapterMedia.Ethernet,
        AdminStatus = AdapterAdminStatus.Up,
        OperStatus = AdapterOperStatus.Down,
        HasDefaultGateway = false,
        IsPhysical = false,
        Luid = 7,
    };

    /// <summary>
    /// One of the WFP / QoS lightweight-filter pseudo-interfaces that Windows stacks on top
    /// of every real NIC. A machine can easily have a dozen; none are real adapters.
    /// </summary>
    internal static AdapterInfo FilterPseudoInterface(string baseName) => new()
    {
        Name = $"{baseName}-QoS Packet Scheduler-0000",
        Description = $"{baseName}-QoS Packet Scheduler-0000",
        Media = AdapterMedia.Ethernet,
        AdminStatus = AdapterAdminStatus.Up,
        OperStatus = AdapterOperStatus.Up,
        HasDefaultGateway = false,
        IsPhysical = false,
        Luid = 8,
    };

    /// <summary>A physical adapter that only the name/description patterns can catch.</summary>
    internal static AdapterInfo PhysicalButExcluded(string name, string description) => new()
    {
        Name = name,
        Description = description,
        Media = AdapterMedia.Ethernet,
        AdminStatus = AdapterAdminStatus.Up,
        OperStatus = AdapterOperStatus.Up,
        HasDefaultGateway = false,
        IsPhysical = true,
        Luid = 6,
    };
}

internal sealed class FakeAdapterProvider : IAdapterProvider
{
    internal List<AdapterInfo> Adapters { get; set; } = new();

    public IReadOnlyList<AdapterInfo> GetAdapters() => Adapters;
}

internal sealed class FakeTimeProvider : TimeProvider
{
    private DateTimeOffset _now = new(2026, 8, 9, 12, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => _now;

    internal void Advance(TimeSpan by) => _now += by;
}
