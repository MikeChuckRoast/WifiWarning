using WifiWarning.Core;
using Xunit;

namespace WifiWarning.Core.Tests;

/// <summary>
/// Integration coverage over the wiring: provider → evaluator → tracker → events.
/// The adapter path is exercised synchronously via Start/Refresh so the tests stay
/// deterministic; only the process-launch test depends on a timer.
/// </summary>
public class WarningServiceTests
{
    private static AppConfig Config() => new()
    {
        AdapterPollSeconds = 1,
        ProcessPollSeconds = 1,
        WatchedProcesses = new List<string> { "Lynx" },
    };

    private sealed class FakeProcessProvider : IProcessProvider
    {
        internal List<string> Names { get; } = new();

        public IReadOnlyCollection<string> GetRunningProcessNames() => Names.ToList();
    }

    private sealed class ThrowingAdapterProvider : IAdapterProvider
    {
        public IReadOnlyList<AdapterInfo> GetAdapters() =>
            throw new InvalidOperationException("interface table unavailable");
    }

    [Fact]
    public void Start_PublishesTheInitialState()
    {
        var adapters = new FakeAdapterProvider
        {
            Adapters = { Adapters.Ethernet(), Adapters.WiFi() },
        };
        var states = new List<EvaluationResult>();

        using var service = new WarningService(Config(), adapters, new FakeProcessProvider());
        service.StateChanged += (_, e) => states.Add(e.Result);
        service.Start();

        Assert.Single(states);
        Assert.Equal(WarningLevel.Warning, states[0].Level);
        Assert.Equal(WarningLevel.Warning, service.Current.Level);
    }

    [Fact]
    public void Refresh_AfterWiFiIsDisabled_PublishesTheClearedState()
    {
        var adapters = new FakeAdapterProvider
        {
            Adapters = { Adapters.Ethernet(), Adapters.WiFi() },
        };
        var states = new List<EvaluationResult>();

        using var service = new WarningService(Config(), adapters, new FakeProcessProvider());
        service.Start();
        service.StateChanged += (_, e) => states.Add(e.Result);

        adapters.Adapters = new List<AdapterInfo> { Adapters.Ethernet() };
        service.Refresh();

        Assert.Single(states);
        Assert.Equal(WarningLevel.None, states[0].Level);
    }

    [Fact]
    public void Refresh_WithNoChange_PublishesNothing()
    {
        var adapters = new FakeAdapterProvider
        {
            Adapters = { Adapters.Ethernet(), Adapters.WiFi() },
        };
        var states = new List<EvaluationResult>();

        using var service = new WarningService(Config(), adapters, new FakeProcessProvider());
        service.Start();
        service.StateChanged += (_, e) => states.Add(e.Result);

        service.Refresh();
        service.Refresh();

        Assert.Empty(states);
    }

    [Fact]
    public void AdapterReadFailure_RaisesFaultedInsteadOfCrashing()
    {
        Exception? captured = null;

        using var service = new WarningService(
            Config(), new ThrowingAdapterProvider(), new FakeProcessProvider());
        service.Faulted += (_, ex) => captured = ex;
        service.Start();

        Assert.NotNull(captured);
        Assert.Equal(WarningLevel.None, service.Current.Level);
    }

    [Fact]
    public async Task WatchedProcessLaunch_RaisesAnEventCarryingCurrentAdapterState()
    {
        var adapters = new FakeAdapterProvider
        {
            Adapters = { Adapters.Ethernet(gateway: true), Adapters.WiFi(gateway: true) },
        };
        var processes = new FakeProcessProvider();
        processes.Names.Add("explorer");

        using var launched = new ManualResetEventSlim();
        WatchedProcessLaunchedEventArgs? captured = null;

        using var service = new WarningService(Config(), adapters, processes);
        service.WatchedProcessLaunched += (_, e) =>
        {
            captured = e;
            launched.Set();
        };

        // Start primes the launch detector with the currently running set.
        service.Start();
        processes.Names.Add("Lynx");

        Assert.True(launched.Wait(TimeSpan.FromSeconds(10)), "process launch was not detected");
        await Task.CompletedTask;

        Assert.Equal("Lynx", captured!.ProcessName);
        Assert.Equal(WarningLevel.Critical, captured.Result.Level);
    }

    [Fact]
    public void Dispose_IsSafeToCallTwice()
    {
        var service = new WarningService(Config(), new FakeAdapterProvider(), new FakeProcessProvider());
        service.Start();

        service.Dispose();
        service.Dispose();
    }
}
