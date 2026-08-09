using System.Net.NetworkInformation;
using System.Runtime.Versioning;

namespace WifiWarning.Core;

public sealed class WarningStateChangedEventArgs : EventArgs
{
    public required EvaluationResult Result { get; init; }
}

public sealed class WatchedProcessLaunchedEventArgs : EventArgs
{
    public required string ProcessName { get; init; }

    /// <summary>Adapter state at the moment of launch.</summary>
    public required EvaluationResult Result { get; init; }
}

/// <summary>
/// Owns the timers and wires the pure pieces together. Events are raised on timer threads;
/// callers on a UI thread must marshal.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WarningService : IDisposable
{
    private readonly IAdapterProvider _adapters;
    private readonly IProcessProvider _processes;
    private readonly AdapterEvaluator _evaluator;
    private readonly WarningStateTracker _tracker = new();
    private readonly ProcessLaunchDetector _launchDetector;
    private readonly System.Timers.Timer _adapterTimer;
    private readonly System.Timers.Timer _processTimer;
    private readonly object _gate = new();
    private bool _disposed;

    public WarningService(
        AppConfig config,
        IAdapterProvider? adapters = null,
        IProcessProvider? processes = null)
    {
        _adapters = adapters ?? new Native.IfTable2AdapterProvider();
        _processes = processes ?? new SystemProcessProvider();
        _evaluator = new AdapterEvaluator(config);
        _launchDetector = new ProcessLaunchDetector(config.WatchedProcesses);

        _adapterTimer = new System.Timers.Timer(Math.Max(1, config.AdapterPollSeconds) * 1000);
        _adapterTimer.Elapsed += (_, _) => RefreshAdapters();

        _processTimer = new System.Timers.Timer(Math.Max(1, config.ProcessPollSeconds) * 1000);
        _processTimer.Elapsed += (_, _) => RefreshProcesses();
    }

    public event EventHandler<WarningStateChangedEventArgs>? StateChanged;

    public event EventHandler<WatchedProcessLaunchedEventArgs>? WatchedProcessLaunched;

    /// <summary>Raised when adapter enumeration fails, so the tray icon can show a fault state.</summary>
    public event EventHandler<Exception>? Faulted;

    public EvaluationResult Current => _tracker.Current;

    public void Start()
    {
        // NetworkChange gives a fast reaction to most changes; the poll is the safety net,
        // because enabling or disabling an adapter does not reliably raise either event.
        NetworkChange.NetworkAddressChanged += OnNetworkChanged;
        NetworkChange.NetworkAvailabilityChanged += OnNetworkChanged;

        _adapterTimer.Start();
        _processTimer.Start();

        RefreshAdapters();
        RefreshProcesses();
    }

    /// <summary>Forces a re-read, e.g. right after the user disables an adapter.</summary>
    public void Refresh() => RefreshAdapters();

    private void OnNetworkChanged(object? sender, EventArgs e) => RefreshAdapters();

    private void RefreshAdapters()
    {
        EvaluationResult result;

        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            try
            {
                result = _evaluator.Evaluate(_adapters.GetAdapters());
            }
            catch (Exception ex)
            {
                Faulted?.Invoke(this, ex);
                return;
            }

            if (!_tracker.TryUpdate(result))
            {
                return;
            }
        }

        StateChanged?.Invoke(this, new WarningStateChangedEventArgs { Result = result });
    }

    private void RefreshProcesses()
    {
        IReadOnlyList<string> launched;
        EvaluationResult current;

        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            try
            {
                launched = _launchDetector.Poll(_processes.GetRunningProcessNames());
            }
            catch (Exception ex)
            {
                Faulted?.Invoke(this, ex);
                return;
            }

            current = _tracker.Current;
        }

        foreach (var name in launched)
        {
            WatchedProcessLaunched?.Invoke(
                this, new WatchedProcessLaunchedEventArgs { ProcessName = name, Result = current });
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
        }

        NetworkChange.NetworkAddressChanged -= OnNetworkChanged;
        NetworkChange.NetworkAvailabilityChanged -= OnNetworkChanged;
        _adapterTimer.Dispose();
        _processTimer.Dispose();
    }
}
