using WifiWarning.Core;
using Xunit;

namespace WifiWarning.Core.Tests;

public class AdapterEvaluatorTests
{
    private static AdapterEvaluator Evaluator(AppConfig? config = null) => new(config ?? new AppConfig());

    // ---- The scenarios the app actually exists for -------------------------------------

    [Fact]
    public void EthernetAlone_DuringTiming_IsClear()
    {
        var result = Evaluator().Evaluate(new[] { Adapters.Ethernet() });

        Assert.Equal(WarningLevel.None, result.Level);
    }

    [Fact]
    public void WiFiAlone_NormalLaptopUse_IsClear()
    {
        // The "two or more adapters" rule makes the app self-silencing away from the track:
        // Wi-Fi on its own is exactly how the laptop is meant to be used at home.
        var result = Evaluator().Evaluate(new[] { Adapters.WiFi(gateway: true) });

        Assert.Equal(WarningLevel.None, result.Level);
    }

    [Fact]
    public void EthernetPlusEnabledWiFi_Warns()
    {
        var result = Evaluator().Evaluate(new[] { Adapters.Ethernet(), Adapters.WiFi() });

        Assert.Equal(WarningLevel.Warning, result.Level);
        Assert.Equal("WI-FI ENABLED", result.Headline);
    }

    [Fact]
    public void EthernetPlusDisabledWiFi_IsClear()
    {
        // The state the user puts the machine into before a meet.
        var result = Evaluator().Evaluate(new[]
        {
            Adapters.Ethernet(),
            Adapters.WiFi(enabled: false),
        });

        Assert.Equal(WarningLevel.None, result.Level);
    }

    [Fact]
    public void EnabledButDisconnectedWiFi_StillWarns()
    {
        // The distinction NetworkInterface cannot make, and the reason the app reads
        // AdminStatus: the adapter is switched on but not associated with an access point.
        var result = Evaluator().Evaluate(new[]
        {
            Adapters.Ethernet(),
            Adapters.WiFi(oper: AdapterOperStatus.Down, gateway: false),
        });

        Assert.Equal(WarningLevel.Warning, result.Level);
    }

    [Fact]
    public void TwoAdaptersHoldingGateways_IsCritical()
    {
        var result = Evaluator().Evaluate(new[]
        {
            Adapters.Ethernet(gateway: true),
            Adapters.WiFi(gateway: true),
        });

        Assert.Equal(WarningLevel.Critical, result.Level);
        Assert.Contains("CONFLICT", result.Headline);
    }

    [Fact]
    public void OnlyOneGateway_IsWarningNotCritical()
    {
        var result = Evaluator().Evaluate(new[]
        {
            Adapters.Ethernet(gateway: true),
            Adapters.WiFi(gateway: false),
        });

        Assert.Equal(WarningLevel.Warning, result.Level);
    }

    [Fact]
    public void NoAdapters_IsClear()
    {
        Assert.Equal(WarningLevel.None, Evaluator().Evaluate(Array.Empty<AdapterInfo>()).Level);
    }

    [Fact]
    public void ThreeActiveAdapters_StillReported()
    {
        var result = Evaluator().Evaluate(new[]
        {
            Adapters.Ethernet(),
            Adapters.WiFi(),
            Adapters.Ethernet("Ethernet 2", gateway: false),
        });

        Assert.Equal(WarningLevel.Warning, result.Level);
        Assert.Equal(3, result.ActiveAdapters.Count);
    }

    // ---- Filtering ---------------------------------------------------------------------

    [Fact]
    public void VirtualAdapters_DoNotCountTowardTheTally()
    {
        var result = Evaluator().Evaluate(new[] { Adapters.Ethernet(), Adapters.Virtual() });

        Assert.Equal(WarningLevel.None, result.Level);
    }

    [Fact]
    public void LoopbackAndTunnel_DoNotCountTowardTheTally()
    {
        var result = Evaluator().Evaluate(new[]
        {
            Adapters.Ethernet(),
            Adapters.Loopback(),
            Adapters.Tunnel(),
        });

        Assert.Equal(WarningLevel.None, result.Level);
    }

    [Fact]
    public void ExcludedByName_DoesNotCount()
    {
        var config = new AppConfig { ExcludedAdapterPatterns = { "Bench Net" } };
        var result = Evaluator(config).Evaluate(new[]
        {
            Adapters.Ethernet(),
            Adapters.PhysicalButExcluded("Bench Net", "Some Real NIC"),
        });

        Assert.Equal(WarningLevel.None, result.Level);
    }

    [Fact]
    public void ExcludedByDescription_DoesNotCount()
    {
        var config = new AppConfig { ExcludedAdapterPatterns = { "ZeroTier" } };
        var result = Evaluator(config).Evaluate(new[]
        {
            Adapters.Ethernet(),
            Adapters.PhysicalButExcluded("Local Area Connection 3", "ZeroTier Virtual Port"),
        });

        Assert.Equal(WarningLevel.None, result.Level);
    }

    [Fact]
    public void ExclusionMatching_IsCaseInsensitive()
    {
        var config = new AppConfig { ExcludedAdapterPatterns = { "hyper-v" } };
        var result = Evaluator(config).Evaluate(new[]
        {
            Adapters.Ethernet(),
            Adapters.PhysicalButExcluded("Net 2", "Hyper-V Virtual Ethernet Adapter"),
        });

        Assert.Equal(WarningLevel.None, result.Level);
    }

    [Fact]
    public void BlankExclusionPattern_DoesNotSwallowEverything()
    {
        // A stray empty string in the config file would otherwise substring-match every
        // adapter and silence the app permanently — the worst possible failure mode here.
        var config = new AppConfig { ExcludedAdapterPatterns = { "", "   " } };
        var result = Evaluator(config).Evaluate(new[] { Adapters.Ethernet(), Adapters.WiFi() });

        Assert.Equal(WarningLevel.Warning, result.Level);
    }

    [Fact]
    public void EmptyExclusionList_LeavesPhysicalAdaptersCounted()
    {
        var config = new AppConfig { ExcludedAdapterPatterns = new List<string>() };
        var result = Evaluator(config).Evaluate(new[] { Adapters.Ethernet(), Adapters.WiFi() });

        Assert.Equal(WarningLevel.Warning, result.Level);
    }

    // ---- Disable candidate --------------------------------------------------------------

    [Fact]
    public void DisableCandidate_IsTheWirelessAdapter()
    {
        var result = Evaluator().Evaluate(new[] { Adapters.Ethernet(), Adapters.WiFi() });

        Assert.NotNull(result.DisableCandidate);
        Assert.Equal("Wi-Fi", result.DisableCandidate!.Name);
    }

    [Fact]
    public void DisableCandidate_PrefersTheWirelessAdapterHoldingAGateway()
    {
        var result = Evaluator().Evaluate(new[]
        {
            Adapters.WiFi("Wi-Fi Idle", gateway: false, oper: AdapterOperStatus.Down),
            Adapters.Ethernet(gateway: true),
            Adapters.WiFi("Wi-Fi Live", gateway: true),
        });

        Assert.Equal(WarningLevel.Critical, result.Level);
        Assert.Equal("Wi-Fi Live", result.DisableCandidate!.Name);
    }

    [Fact]
    public void DisableCandidate_IsNullWhenNoWirelessInvolved()
    {
        var result = Evaluator().Evaluate(new[]
        {
            Adapters.Ethernet("Ethernet", gateway: true),
            Adapters.Ethernet("Ethernet 2", gateway: false),
        });

        Assert.Equal(WarningLevel.Warning, result.Level);
        Assert.Null(result.DisableCandidate);
        Assert.Equal("TWO NETWORK ADAPTERS ENABLED", result.Headline);
    }

    // ---- Presentation -------------------------------------------------------------------

    [Fact]
    public void Detail_DescribesEachActiveAdapterState()
    {
        var result = Evaluator().Evaluate(new[]
        {
            Adapters.Ethernet(gateway: true),
            Adapters.WiFi(gateway: false, oper: AdapterOperStatus.Down),
        });

        Assert.Contains("Ethernet (gateway)", result.Detail);
        Assert.Contains("Wi-Fi (idle)", result.Detail);
    }

    [Fact]
    public void Detail_MarksConnectedAdapterWithoutGateway()
    {
        var result = Evaluator().Evaluate(new[]
        {
            Adapters.Ethernet(gateway: true),
            Adapters.WiFi(gateway: false, oper: AdapterOperStatus.Up),
        });

        Assert.Contains("Wi-Fi (connected)", result.Detail);
    }

    [Fact]
    public void ClearResult_HasNoText()
    {
        var result = Evaluator().Evaluate(new[] { Adapters.Ethernet() });

        Assert.Equal(string.Empty, result.Headline);
        Assert.Empty(result.ActiveAdapters);
    }

    // ---- IsCountable in isolation -------------------------------------------------------

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(false, true, false)]  // disabled
    [InlineData(true, false, false)]  // not physical
    public void IsCountable_RespectsEnabledAndPhysical(bool enabled, bool physical, bool expected)
    {
        var adapter = Adapters.WiFi(enabled: enabled) with { IsPhysical = physical };

        Assert.Equal(expected, Evaluator().IsCountable(adapter));
    }
}
