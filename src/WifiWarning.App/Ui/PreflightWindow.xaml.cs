using System.Windows;
using WifiWarning.Core;

namespace WifiWarning.App.Ui;

/// <summary>
/// The modal shown when a watched process (Lynx) starts while adapters are conflicting.
/// Unlike the banner this one is meant to interrupt, so it activates and takes focus.
/// </summary>
public partial class PreflightWindow : Window
{
    private readonly EvaluationResult _result;
    private readonly IAdapterController _controller;

    public PreflightWindow(string processName, EvaluationResult result, IAdapterController controller)
    {
        InitializeComponent();

        _result = result;
        _controller = controller;

        HeadlineText.Text = result.Headline;
        SubtitleText.Text =
            $"{processName} is starting, but more than one network adapter is active. " +
            "Two active adapters can send timing traffic down the wrong route.";

        AdapterList.ItemsSource = result.ActiveAdapters
            .Select(a =>
            {
                var state = a.HasDefaultGateway
                    ? "routing (has gateway)"
                    : a.OperStatus == AdapterOperStatus.Up ? "connected" : "enabled, idle";
                return $"{a.Name,-24} {state}";
            })
            .ToList();

        DisableButton.Visibility = result.DisableCandidate is null
            ? Visibility.Collapsed
            : Visibility.Visible;
    }

    /// <summary>True when the user disabled the adapter from this dialog.</summary>
    public bool AdapterDisabled { get; private set; }

    private void OnDisableClick(object sender, RoutedEventArgs e)
    {
        if (_result.DisableCandidate is not { } adapter)
        {
            return;
        }

        DisableButton.IsEnabled = false;

        if (_controller.TryDisable(adapter, out var error))
        {
            AdapterDisabled = true;
            Close();
            return;
        }

        DisableButton.IsEnabled = true;
        ErrorText.Text = error ?? "Could not disable the adapter.";
        ErrorText.Visibility = Visibility.Visible;
    }

    private void OnContinueClick(object sender, RoutedEventArgs e) => Close();
}
