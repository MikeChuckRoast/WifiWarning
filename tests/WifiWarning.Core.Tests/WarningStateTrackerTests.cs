using WifiWarning.Core;
using Xunit;

namespace WifiWarning.Core.Tests;

public class WarningStateTrackerTests
{
    private static readonly AdapterEvaluator Evaluator = new(new AppConfig());

    private static EvaluationResult Evaluate(params AdapterInfo[] adapters) =>
        Evaluator.Evaluate(adapters);

    [Fact]
    public void FirstUpdate_IsAlwaysAChange()
    {
        // Startup must push an initial state to the UI even when that state is "clear".
        Assert.True(new WarningStateTracker().TryUpdate(EvaluationResult.Clear));
    }

    [Fact]
    public void RepeatedIdenticalState_IsNotAChange()
    {
        var tracker = new WarningStateTracker();
        var state = Evaluate(Adapters.Ethernet(), Adapters.WiFi());

        Assert.True(tracker.TryUpdate(state));
        Assert.False(tracker.TryUpdate(Evaluate(Adapters.Ethernet(), Adapters.WiFi())));
    }

    [Fact]
    public void EscalationToCritical_IsAChange()
    {
        var tracker = new WarningStateTracker();
        tracker.TryUpdate(Evaluate(Adapters.Ethernet(gateway: true), Adapters.WiFi(gateway: false)));

        Assert.True(tracker.TryUpdate(
            Evaluate(Adapters.Ethernet(gateway: true), Adapters.WiFi(gateway: true))));
    }

    [Fact]
    public void WiFiBeingDisabled_IsAChange()
    {
        var tracker = new WarningStateTracker();
        tracker.TryUpdate(Evaluate(Adapters.Ethernet(), Adapters.WiFi()));

        Assert.True(tracker.TryUpdate(Evaluate(Adapters.Ethernet(), Adapters.WiFi(enabled: false))));
        Assert.Equal(WarningLevel.None, tracker.Current.Level);
    }

    [Fact]
    public void AdapterEnumerationOrder_DoesNotCountAsAChange()
    {
        // GetIfTable2 does not guarantee a stable row order, and a reordered list must not
        // make the banner re-render on every poll.
        var tracker = new WarningStateTracker();
        tracker.TryUpdate(Evaluate(Adapters.Ethernet(), Adapters.WiFi()));

        Assert.False(tracker.TryUpdate(Evaluate(Adapters.WiFi(), Adapters.Ethernet())));
    }

    [Fact]
    public void LinkStateChangeOnAnActiveAdapter_IsAChange()
    {
        var tracker = new WarningStateTracker();
        tracker.TryUpdate(Evaluate(Adapters.Ethernet(), Adapters.WiFi(oper: AdapterOperStatus.Down)));

        Assert.True(tracker.TryUpdate(
            Evaluate(Adapters.Ethernet(), Adapters.WiFi(oper: AdapterOperStatus.Up))));
    }

    [Fact]
    public void DifferentAdapterSet_IsAChange()
    {
        var tracker = new WarningStateTracker();
        tracker.TryUpdate(Evaluate(Adapters.Ethernet(), Adapters.WiFi()));

        Assert.True(tracker.TryUpdate(
            Evaluate(Adapters.Ethernet(), Adapters.Ethernet("Ethernet 2", gateway: false))));
    }

    [Fact]
    public void Current_ExposesTheLastAcceptedState()
    {
        var tracker = new WarningStateTracker();
        var state = Evaluate(Adapters.Ethernet(gateway: true), Adapters.WiFi(gateway: true));

        tracker.TryUpdate(state);

        Assert.Equal(WarningLevel.Critical, tracker.Current.Level);
    }

    [Fact]
    public void AllClearStates_ShareOneSignature()
    {
        Assert.Equal(
            WarningStateTracker.Signature(EvaluationResult.Clear),
            WarningStateTracker.Signature(Evaluate(Adapters.Ethernet())));
    }
}
