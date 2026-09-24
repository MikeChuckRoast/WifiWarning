using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
using WifiWarning.App.Ui;
using WifiWarning.Core;
using Screen = System.Windows.Forms.Screen;

namespace WifiWarning.App;

public partial class App : System.Windows.Application
{
    private const string InstanceMutexName = @"Local\WifiWarning.SingleInstance";

    private Mutex? _instanceMutex;
    private AppConfig _config = new();
    private WarningService? _service;
    private TrayIconController? _tray;
    private IAdapterController _controller = new NetshAdapterController();
    private SnoozeState _snooze = new();
    private DispatcherTimer? _snoozeTimer;
    private readonly List<BannerWindow> _banners = new();
    private bool _preflightOpen;
    private bool _snoozeDialogOpen;
    private DateTime? _testBannerUntil;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        if (e.Args.Any(a => a.Equals("--diagnose", StringComparison.OrdinalIgnoreCase)))
        {
            RunDiagnostics();
            Shutdown();
            return;
        }

        _instanceMutex = new Mutex(initiallyOwned: true, InstanceMutexName, out var isFirstInstance);
        if (!isFirstInstance)
        {
            // A second copy would stack a second banner on the same screen.
            Shutdown();
            return;
        }

        _config = AppConfig.LoadOrCreate();
        _snooze = new SnoozeState();

        _tray = new TrayIconController(_config);
        _tray.SnoozeRequested += OnSnoozeRequested;
        _tray.CustomSnoozeRequested += OnCustomSnoozeRequested;
        _tray.OpenConfigRequested += OnOpenConfigRequested;
        _tray.DiagnosticsRequested += (_, _) => RunDiagnostics();
        _tray.TestBannerRequested += (_, _) => ShowTestBanner();
        _tray.ExitRequested += (_, _) => Shutdown();

        _service = new WarningService(_config);
        _service.StateChanged += OnStateChanged;
        _service.WatchedProcessLaunched += OnWatchedProcessLaunched;
        _service.Faulted += OnFaulted;

        // The banner is only rebuilt when the monitor layout changes; otherwise a docked
        // laptop that gains a screen would leave the warning on the wrong display.
        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;

        _snoozeTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };
        _snoozeTimer.Tick += (_, _) => ApplyCurrentState();
        _snoozeTimer.Start();

        _service.Start();

        if (e.Args.Any(a => a.Equals("--test-banner", StringComparison.OrdinalIgnoreCase)))
        {
            ShowTestBanner();
        }
    }

    /// <summary>
    /// Puts a synthetic warning on screen so the banner can be checked before a meet without
    /// having to actually re-enable Wi-Fi. Reverts to the real state afterwards.
    /// </summary>
    private void ShowTestBanner()
    {
        _testBannerUntil = DateTime.UtcNow + TimeSpan.FromSeconds(15);
        ApplyState(TestResult);

        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };
        timer.Tick += (s, _) =>
        {
            ((DispatcherTimer)s!).Stop();
            _testBannerUntil = null;
            ApplyCurrentState();
        };
        timer.Start();
    }

    private static EvaluationResult TestResult { get; } = new()
    {
        Level = WarningLevel.Critical,
        ActiveAdapters = Array.Empty<AdapterInfo>(),
        DisableCandidate = null,
        Headline = "TEST — THIS IS WHAT THE WARNING LOOKS LIKE",
        Detail = "No action needed. This banner clears itself after 15 seconds.",
    };

    protected override void OnExit(ExitEventArgs e)
    {
        SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
        _snoozeTimer?.Stop();
        _service?.Dispose();
        _tray?.Dispose();
        CloseBanners();

        if (_instanceMutex is not null)
        {
            _instanceMutex.Dispose();
            _instanceMutex = null;
        }

        base.OnExit(e);
    }

    private void OnStateChanged(object? sender, WarningStateChangedEventArgs e) =>
        Dispatcher.Invoke(() =>
        {
            // Any genuine change cancels a snooze — the user snoozed a specific situation,
            // not every situation from here on.
            _snooze.Clear();
            ApplyState(e.Result);
        });

    private void OnFaulted(object? sender, Exception e) =>
        Dispatcher.Invoke(() => _tray?.ShowFault(e.Message));

    private void ApplyCurrentState() => ApplyState(_service?.Current ?? EvaluationResult.Clear);

    private void ApplyState(EvaluationResult result)
    {
        // A test banner outranks the real state until it expires, so a poll tick or an
        // adapter change part-way through does not blank the thing being tested.
        if (_testBannerUntil is { } until && DateTime.UtcNow < until && !ReferenceEquals(result, TestResult))
        {
            return;
        }

        var snoozed = _snooze.IsActive;
        _tray?.Update(result, snoozed);

        if (result.Level == WarningLevel.None || snoozed)
        {
            CloseBanners();
            return;
        }

        EnsureBanners();

        foreach (var banner in _banners)
        {
            banner.Apply(result);
        }
    }

    private void EnsureBanners()
    {
        if (_banners.Count > 0)
        {
            return;
        }

        var screens = _config.BannerOnAllMonitors
            ? Screen.AllScreens
            : new[] { Screen.PrimaryScreen ?? Screen.AllScreens[0] };

        foreach (var screen in screens)
        {
            var banner = new BannerWindow(screen, _config);
            banner.DisableRequested += OnDisableRequested;
            _banners.Add(banner);
            banner.Show();
        }
    }

    private void CloseBanners()
    {
        foreach (var banner in _banners)
        {
            banner.DisableRequested -= OnDisableRequested;
            banner.Close();
        }

        _banners.Clear();
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e) =>
        Dispatcher.Invoke(() =>
        {
            CloseBanners();
            ApplyCurrentState();
        });

    private void OnDisableRequested(object? sender, EventArgs e)
    {
        var result = _service?.Current;
        if (result?.DisableCandidate is not { } adapter)
        {
            return;
        }

        if (_controller.TryDisable(adapter, out var error))
        {
            _service?.Refresh();
            return;
        }

        if (error is not null)
        {
            _tray?.ShowFault(error);
        }
    }

    private void OnWatchedProcessLaunched(object? sender, WatchedProcessLaunchedEventArgs e) =>
        Dispatcher.Invoke(() =>
        {
            // Re-read rather than trusting the snapshot taken by the process poll: adapters
            // may have changed in the seconds since, and a stale dialog is worse than none.
            _service?.Refresh();
            var result = _service?.Current ?? EvaluationResult.Clear;

            if (result.Level == WarningLevel.None || _preflightOpen)
            {
                return;
            }

            _preflightOpen = true;

            try
            {
                var dialog = new PreflightWindow(e.ProcessName, result, _controller);
                dialog.ShowDialog();

                if (dialog.AdapterDisabled)
                {
                    _service?.Refresh();
                }
            }
            finally
            {
                _preflightOpen = false;
            }
        });

    private void OnSnoozeRequested(object? sender, EventArgs e) =>
        Dispatcher.Invoke(() =>
        {
            _snooze.Snooze(TimeSpan.FromMinutes(_config.SnoozeMinutes));
            ApplyCurrentState();
        });

    private void OnCustomSnoozeRequested(object? sender, EventArgs e) =>
        Dispatcher.Invoke(() =>
        {
            if (_snoozeDialogOpen)
            {
                return;
            }

            _snoozeDialogOpen = true;

            try
            {
                var dialog = new SnoozeWindow(_config.SnoozeMinutes);
                if (dialog.ShowDialog() == true && dialog.Duration is { } duration)
                {
                    _snooze.Snooze(duration);
                    ApplyCurrentState();
                }
            }
            finally
            {
                _snoozeDialogOpen = false;
            }
        });

    /// <summary>
    /// Writes an adapter report next to the executable and opens it. Reached via
    /// "WifiWarning.exe --diagnose" or the tray menu; the app has no console to print to.
    /// </summary>
    private void RunDiagnostics()
    {
        var config = AppConfig.LoadOrCreate();
        var path = Path.Combine(Path.GetTempPath(), "wifiwarning-diagnostics.txt");

        try
        {
            var adapters = new Core.Native.IfTable2AdapterProvider().GetAdapters();
            var result = new AdapterEvaluator(config).Evaluate(adapters);

            File.WriteAllText(path, DiagnosticsReport.Build(adapters, config, result));
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(
                $"Could not produce the diagnostics report.\n\n{ex.Message}",
                "Wifi Warning",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private void OnOpenConfigRequested(object? sender, EventArgs e)
    {
        var path = _config.LoadedFrom ?? AppConfig.DefaultPath;

        try
        {
            if (!File.Exists(path))
            {
                _config.Save(path);
            }

            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is IOException or System.ComponentModel.Win32Exception)
        {
            _tray?.ShowFault(ex.Message);
        }
    }
}
