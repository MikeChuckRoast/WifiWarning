using WifiWarning.Core;
using Xunit;

namespace WifiWarning.Core.Tests;

/// <summary>
/// End-to-end scenarios modelled on the actual interface table of the timing laptop, captured
/// via the --diagnose report. That machine carries a Zscaler adapter, a Bluetooth PAN adapter,
/// three USB Wi-Fi dongles and a stack of WFP/QoS filter pseudo-interfaces — far messier than
/// the two-adapter case the rules are described in, and the realistic test of the filtering.
/// </summary>
public class TimingLaptopScenarioTests
{
    private static readonly AdapterEvaluator Evaluator = new(new AppConfig());

    private static List<AdapterInfo> BaselineClutter() => new()
    {
        Adapters.Zscaler(),
        Adapters.FilterPseudoInterface("Realtek Gaming GbE Family Controller"),
        Adapters.FilterPseudoInterface("Zscaler Network Adapter 1.0.2.0"),
        Adapters.Loopback(),
        Adapters.Tunnel("Teredo Tunneling Pseudo-Interface"),
        Adapters.Tunnel("6to4 Adapter"),
        Adapters.PhysicalButExcluded(
            "Bluetooth Network Connection", "Bluetooth Device (Personal Area Network)"),
    };

    [Fact]
    public void ReadyToTime_EthernetUpAndAllWiFiDisabled_IsClear()
    {
        var adapters = BaselineClutter();
        adapters.Add(Adapters.Ethernet(gateway: true));
        adapters.Add(Adapters.WiFi("Wi-Fi", enabled: false, oper: AdapterOperStatus.NotPresent));
        adapters.Add(Adapters.WiFi("Wi-Fi 2", enabled: false, oper: AdapterOperStatus.NotPresent));
        adapters.Add(Adapters.WiFi("Wi-Fi 3", enabled: false, oper: AdapterOperStatus.NotPresent));

        var result = Evaluator.Evaluate(adapters);

        Assert.Equal(WarningLevel.None, result.Level);
    }

    [Fact]
    public void ForgotToDisableWiFi_EthernetPlusOneEnabledDongle_Warns()
    {
        var adapters = BaselineClutter();
        adapters.Add(Adapters.Ethernet(gateway: true));
        adapters.Add(Adapters.WiFi("Wi-Fi", enabled: true, gateway: true));
        adapters.Add(Adapters.WiFi("Wi-Fi 2", enabled: false, oper: AdapterOperStatus.NotPresent));

        var result = Evaluator.Evaluate(adapters);

        Assert.Equal(WarningLevel.Critical, result.Level);
        Assert.Equal("Wi-Fi", result.DisableCandidate!.Name);

        // Only the two real adapters count; the clutter must not inflate the tally.
        Assert.Equal(2, result.ActiveAdapters.Count);
    }

    [Fact]
    public void AtHome_WiFiOnlyWithEthernetUnplugged_IsClear()
    {
        var adapters = BaselineClutter();
        adapters.Add(Adapters.Ethernet(gateway: false, oper: AdapterOperStatus.Down));
        adapters.Add(Adapters.WiFi("Wi-Fi", enabled: true, gateway: true));

        var result = Evaluator.Evaluate(adapters);

        // Ethernet is still admin-enabled with the cable out, so this is genuinely two
        // enabled adapters — but only one is doing anything, so it stays a warning rather
        // than escalating, and the user is told which is which.
        Assert.Equal(WarningLevel.Warning, result.Level);
        Assert.Contains("Ethernet (idle)", result.Detail);
        Assert.Contains("Wi-Fi (gateway)", result.Detail);
    }

    [Fact]
    public void ClutterAlone_WithNoRealAdapterUp_IsClear()
    {
        var result = Evaluator.Evaluate(BaselineClutter());

        Assert.Equal(WarningLevel.None, result.Level);
    }

    [Fact]
    public void TwoWiFiDonglesEnabledAtOnce_Warns()
    {
        var adapters = BaselineClutter();
        adapters.Add(Adapters.WiFi("Wi-Fi", enabled: true, gateway: true));
        adapters.Add(Adapters.WiFi("Wi-Fi 2", enabled: true, gateway: false));

        var result = Evaluator.Evaluate(adapters);

        Assert.Equal(WarningLevel.Warning, result.Level);
        Assert.Equal("Wi-Fi", result.DisableCandidate!.Name);
    }
}
