using System.Globalization;

namespace WifiWarning.Core;

/// <summary>
/// Validates the free-text minutes typed into the custom snooze dialog.
/// </summary>
public static class SnoozeDuration
{
    /// <summary>
    /// Upper bound on a custom snooze. Longer than a full meet day is almost certainly a typo,
    /// and an accidental week-long snooze would silence the app when it matters.
    /// </summary>
    public const int MaxMinutes = 24 * 60;

    public static bool TryParseMinutes(string? text, out TimeSpan duration, out string? error)
    {
        duration = TimeSpan.Zero;

        if (!int.TryParse(text?.Trim(), NumberStyles.None, CultureInfo.CurrentCulture, out var minutes))
        {
            error = "Enter a whole number of minutes.";
            return false;
        }

        if (minutes < 1 || minutes > MaxMinutes)
        {
            error = $"Enter between 1 and {MaxMinutes} minutes.";
            return false;
        }

        duration = TimeSpan.FromMinutes(minutes);
        error = null;
        return true;
    }
}
