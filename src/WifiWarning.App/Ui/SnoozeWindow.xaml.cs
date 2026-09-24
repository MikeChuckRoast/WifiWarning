using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using WifiWarning.Core;

namespace WifiWarning.App.Ui;

/// <summary>
/// Asks for a custom snooze length. <see cref="Duration"/> is set only when the user confirms
/// a valid value.
/// </summary>
public partial class SnoozeWindow : Window
{
    public SnoozeWindow(int initialMinutes)
    {
        InitializeComponent();

        MinutesBox.Text = initialMinutes.ToString(CultureInfo.CurrentCulture);
        Loaded += (_, _) =>
        {
            // The tray menu leaves focus elsewhere; without this the first keystrokes are lost.
            Activate();
            MinutesBox.Focus();
            MinutesBox.SelectAll();
        };
    }

    public TimeSpan? Duration { get; private set; }

    private void OnSnoozeClick(object sender, RoutedEventArgs e)
    {
        if (!SnoozeDuration.TryParseMinutes(MinutesBox.Text, out var duration, out var error))
        {
            ErrorText.Text = error;
            ErrorText.Visibility = Visibility.Visible;
            MinutesBox.Focus();
            MinutesBox.SelectAll();
            return;
        }

        Duration = duration;
        DialogResult = true;
    }

    private void OnMinutesChanged(object sender, TextChangedEventArgs e) =>
        ErrorText.Visibility = Visibility.Collapsed;
}
