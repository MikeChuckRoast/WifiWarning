using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using WifiWarning.Core;
using Screen = System.Windows.Forms.Screen;

namespace WifiWarning.App.Ui;

/// <summary>
/// The persistent warning strip. One instance per monitor it is shown on.
///
/// It is deliberately not click-through: WS_EX_TRANSPARENT would pass clicks to the window
/// underneath, but it would also make the "Disable Wi-Fi" button unreachable. WS_EX_NOACTIVATE
/// gives the important half of that behaviour — the banner never takes focus from the timing
/// software — while keeping the button usable.
/// </summary>
public partial class BannerWindow : Window
{
    private readonly Screen _screen;
    private readonly AppConfig _config;
    private readonly DispatcherTimer _topmostTimer;
    private Storyboard? _pulse;
    private IntPtr _handle;

    public BannerWindow(Screen screen, AppConfig config)
    {
        InitializeComponent();

        _screen = screen;
        _config = config;

        _topmostTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _topmostTimer.Tick += (_, _) =>
        {
            if (_handle != IntPtr.Zero)
            {
                Interop.ReassertTopmost(_handle);
            }
        };
    }

    /// <summary>Raised when the user clicks the disable button.</summary>
    public event EventHandler? DisableRequested;

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);

        _handle = new WindowInteropHelper(this).Handle;
        Interop.MakeNonActivatingToolWindow(_handle);
        PositionOnScreen();
        _topmostTimer.Start();
    }

    protected override void OnClosed(EventArgs e)
    {
        _topmostTimer.Stop();
        _pulse?.Stop(this);
        base.OnClosed(e);
    }

    /// <summary>
    /// Positions the banner in physical pixels via SetWindowPos rather than by setting
    /// Left/Top/Width/Height. Screen bounds are in device pixels while WPF properties are in
    /// DIPs, and on a mixed-DPI multi-monitor setup converting between them is a reliable
    /// source of half-off-screen windows. Only the configured height is DPI-scaled, so the
    /// bar stays the same apparent size on every display.
    /// </summary>
    private void PositionOnScreen()
    {
        var work = _screen.WorkingArea;
        var scale = VisualTreeHelper.GetDpi(this).DpiScaleY;
        var height = Math.Max(24, (int)Math.Round(_config.BannerHeight * scale));

        var top = _config.BannerPosition == BannerPosition.Bottom
            ? work.Bottom - height
            : work.Top;

        Interop.MoveWindow(_handle, work.Left, top, work.Width, height);
    }

    public void Apply(EvaluationResult result)
    {
        HeadlineText.Text = result.Headline;
        DetailText.Text = result.Detail;
        DisableButton.Visibility = result.DisableCandidate is null
            ? Visibility.Collapsed
            : Visibility.Visible;

        if (result.Level == WarningLevel.Critical)
        {
            Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x8C, 0x06, 0x02));
            StartPulse();
        }
        else
        {
            Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0xC4, 0x14, 0x0E));
            StopPulse();
        }

        // Re-run positioning: the taskbar may have been moved or auto-hidden since we last
        // measured, which changes the working area.
        if (_handle != IntPtr.Zero)
        {
            PositionOnScreen();
        }
    }

    private void StartPulse()
    {
        if (_pulse is not null)
        {
            return;
        }

        var animation = new DoubleAnimation
        {
            From = 0.0,
            To = 0.55,
            Duration = TimeSpan.FromMilliseconds(750),
            AutoReverse = true,
            RepeatBehavior = RepeatBehavior.Forever,
        };

        Storyboard.SetTarget(animation, PulseOverlay);
        Storyboard.SetTargetProperty(animation, new PropertyPath(OpacityProperty));

        _pulse = new Storyboard();
        _pulse.Children.Add(animation);
        _pulse.Begin(this, true);
    }

    private void StopPulse()
    {
        if (_pulse is null)
        {
            return;
        }

        _pulse.Stop(this);
        _pulse = null;
        PulseOverlay.Opacity = 0;
    }

    private void OnDisableClick(object sender, RoutedEventArgs e) =>
        DisableRequested?.Invoke(this, EventArgs.Empty);
}
