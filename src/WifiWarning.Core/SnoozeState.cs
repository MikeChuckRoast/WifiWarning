namespace WifiWarning.Core;

/// <summary>
/// Tracks a temporary "hide the banner" request from the tray menu.
/// </summary>
public sealed class SnoozeState
{
    private readonly TimeProvider _time;
    private DateTimeOffset? _until;

    public SnoozeState(TimeProvider? time = null) => _time = time ?? TimeProvider.System;

    public bool IsActive => _until is { } until && _time.GetUtcNow() < until;

    public DateTimeOffset? Until => IsActive ? _until : null;

    public void Snooze(TimeSpan duration) => _until = _time.GetUtcNow() + duration;

    public void Clear() => _until = null;
}
