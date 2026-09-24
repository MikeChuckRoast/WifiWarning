using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using WifiWarning.Core;
using WinForms = System.Windows.Forms;

namespace WifiWarning.App;

/// <summary>
/// Tray presence. Its main job is not the warning itself — the banner does that — but
/// answering "is the monitor actually running?". A warning-only app that has silently
/// crashed looks exactly like one reporting all-clear.
/// </summary>
[SupportedOSPlatform("windows")]
internal sealed class TrayIconController : IDisposable
{
    private readonly WinForms.NotifyIcon _icon;
    private readonly WinForms.ToolStripMenuItem _snoozeItem;
    private readonly WinForms.ToolStripMenuItem _customSnoozeItem;
    private readonly WinForms.ToolStripMenuItem _autoStartItem;
    private readonly List<IntPtr> _iconHandles = new();
    private readonly Icon _clearIcon;
    private readonly Icon _warningIcon;
    private readonly Icon _criticalIcon;
    private readonly Icon _faultIcon;
    private bool _disposed;

    internal TrayIconController(AppConfig config)
    {
        _clearIcon = CreateDotIcon(Color.FromArgb(0x2E, 0xA0, 0x43));
        _warningIcon = CreateDotIcon(Color.FromArgb(0xC4, 0x14, 0x0E));
        _criticalIcon = CreateDotIcon(Color.FromArgb(0xFF, 0x3B, 0x2E));
        _faultIcon = CreateDotIcon(Color.FromArgb(0x8A, 0x8A, 0x8A));

        _snoozeItem = new WinForms.ToolStripMenuItem($"Snooze {config.SnoozeMinutes} minutes");
        _snoozeItem.Click += (_, _) => SnoozeRequested?.Invoke(this, EventArgs.Empty);

        _customSnoozeItem = new WinForms.ToolStripMenuItem("Snooze for...");
        _customSnoozeItem.Click += (_, _) => CustomSnoozeRequested?.Invoke(this, EventArgs.Empty);

        _autoStartItem = new WinForms.ToolStripMenuItem("Start with Windows")
        {
            CheckOnClick = true,
            Checked = AutoStart.IsEnabled,
        };
        _autoStartItem.Click += OnAutoStartClick;

        var openConfig = new WinForms.ToolStripMenuItem("Open config file...");
        openConfig.Click += (_, _) => OpenConfigRequested?.Invoke(this, EventArgs.Empty);

        var diagnostics = new WinForms.ToolStripMenuItem("Show adapter diagnostics...");
        diagnostics.Click += (_, _) => DiagnosticsRequested?.Invoke(this, EventArgs.Empty);

        var testBanner = new WinForms.ToolStripMenuItem("Test banner (15 seconds)");
        testBanner.Click += (_, _) => TestBannerRequested?.Invoke(this, EventArgs.Empty);

        var exit = new WinForms.ToolStripMenuItem("Exit");
        exit.Click += (_, _) => ExitRequested?.Invoke(this, EventArgs.Empty);

        var menu = new WinForms.ContextMenuStrip();
        menu.Items.Add(_snoozeItem);
        menu.Items.Add(_customSnoozeItem);
        menu.Items.Add(_autoStartItem);
        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add(openConfig);
        menu.Items.Add(diagnostics);
        menu.Items.Add(testBanner);
        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add(exit);

        _icon = new WinForms.NotifyIcon
        {
            Icon = _clearIcon,
            Text = "Wifi Warning — network OK",
            Visible = true,
            ContextMenuStrip = menu,
        };
    }

    internal event EventHandler? SnoozeRequested;

    internal event EventHandler? CustomSnoozeRequested;

    internal event EventHandler? OpenConfigRequested;

    internal event EventHandler? DiagnosticsRequested;

    internal event EventHandler? TestBannerRequested;

    internal event EventHandler? ExitRequested;

    internal void Update(EvaluationResult result, bool snoozed)
    {
        _icon.Icon = result.Level switch
        {
            WarningLevel.Critical => _criticalIcon,
            WarningLevel.Warning => _warningIcon,
            _ => _clearIcon,
        };

        var text = result.Level == WarningLevel.None
            ? "Wifi Warning — one active adapter, OK"
            : $"Wifi Warning — {result.Headline}";

        if (snoozed)
        {
            text += " (snoozed)";
        }

        // NotifyIcon.Text throws above 63 characters.
        _icon.Text = text.Length > 63 ? text[..63] : text;
        _snoozeItem.Enabled = result.Level != WarningLevel.None;
        _customSnoozeItem.Enabled = _snoozeItem.Enabled;
    }

    internal void ShowFault(string message)
    {
        _icon.Icon = _faultIcon;
        _icon.Text = "Wifi Warning — adapter read failed";
        _icon.ShowBalloonTip(5000, "Wifi Warning", message, WinForms.ToolTipIcon.Warning);
    }

    private void OnAutoStartClick(object? sender, EventArgs e)
    {
        if (AutoStart.TrySet(_autoStartItem.Checked, out var error))
        {
            return;
        }

        // Roll the checkbox back so it never claims a state the registry does not have.
        _autoStartItem.Checked = !_autoStartItem.Checked;
        _icon.ShowBalloonTip(
            5000, "Wifi Warning", error ?? "Could not change startup setting.", WinForms.ToolTipIcon.Error);
    }

    /// <summary>
    /// Builds a flat coloured dot icon at runtime so the app ships as a single file with no
    /// .ico resources to keep in sync.
    /// </summary>
    private Icon CreateDotIcon(Color color)
    {
        using var bitmap = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var brush = new SolidBrush(color);
            g.FillEllipse(brush, 3, 3, 26, 26);
            using var pen = new Pen(Color.FromArgb(90, Color.Black), 2);
            g.DrawEllipse(pen, 3, 3, 26, 26);
        }

        // GetHicon hands back an unmanaged icon that Icon.FromHandle does not own, so the
        // handle is tracked and destroyed explicitly in Dispose.
        var handle = bitmap.GetHicon();
        _iconHandles.Add(handle);
        return Icon.FromHandle(handle);
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _icon.Visible = false;
        _icon.Dispose();

        foreach (var handle in _iconHandles)
        {
            DestroyIcon(handle);
        }

        _iconHandles.Clear();
    }
}
