namespace WifiWarning.Core;

public enum WarningLevel
{
    /// <summary>Zero or one active adapter — nothing to say.</summary>
    None,

    /// <summary>Two or more adapters enabled. The "you forgot to switch Wi-Fi off" case.</summary>
    Warning,

    /// <summary>Two or more enabled adapters hold a default gateway — a live routing conflict.</summary>
    Critical,
}

public sealed record EvaluationResult
{
    public required WarningLevel Level { get; init; }

    /// <summary>Enabled, non-excluded adapters — the set the tally was taken from.</summary>
    public required IReadOnlyList<AdapterInfo> ActiveAdapters { get; init; }

    /// <summary>
    /// The wireless adapter to offer for one-click disabling, or null when the conflict does
    /// not involve Wi-Fi (two Ethernet adapters, say) and we have nothing safe to recommend.
    /// </summary>
    public required AdapterInfo? DisableCandidate { get; init; }

    public required string Headline { get; init; }

    public required string Detail { get; init; }

    public static EvaluationResult Clear { get; } = new()
    {
        Level = WarningLevel.None,
        ActiveAdapters = Array.Empty<AdapterInfo>(),
        DisableCandidate = null,
        Headline = string.Empty,
        Detail = string.Empty,
    };
}

/// <summary>
/// Turns a list of adapters into a warning decision. Deliberately pure: no I/O, no statics,
/// no clock. Everything interesting about this app's behaviour is decided here and is
/// therefore directly testable.
/// </summary>
public sealed class AdapterEvaluator
{
    private readonly AppConfig _config;

    public AdapterEvaluator(AppConfig config) => _config = config;

    /// <summary>
    /// True when the adapter should count toward the active tally: enabled, physical,
    /// not a loopback/tunnel, and not matched by the user's exclusion patterns.
    /// </summary>
    public bool IsCountable(AdapterInfo adapter)
    {
        if (!adapter.IsEnabled)
        {
            return false;
        }

        if (adapter.Media is AdapterMedia.Loopback or AdapterMedia.Tunnel)
        {
            return false;
        }

        if (!adapter.IsPhysical)
        {
            return false;
        }

        foreach (var pattern in _config.ExcludedAdapterPatterns)
        {
            if (string.IsNullOrWhiteSpace(pattern))
            {
                continue;
            }

            if (adapter.Name.Contains(pattern, StringComparison.OrdinalIgnoreCase) ||
                adapter.Description.Contains(pattern, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }

    public EvaluationResult Evaluate(IReadOnlyList<AdapterInfo> adapters)
    {
        var active = adapters.Where(IsCountable).ToList();

        if (active.Count < 2)
        {
            return EvaluationResult.Clear;
        }

        var routed = active.Where(a => a.HasDefaultGateway).ToList();
        var level = routed.Count >= 2 ? WarningLevel.Critical : WarningLevel.Warning;

        // Prefer a wireless adapter that is actually holding a gateway — that is the one
        // doing damage. Otherwise fall back to any enabled wireless adapter.
        var candidate = routed.FirstOrDefault(a => a.IsWireless)
                        ?? active.FirstOrDefault(a => a.IsWireless);

        return new EvaluationResult
        {
            Level = level,
            ActiveAdapters = active,
            DisableCandidate = candidate,
            Headline = BuildHeadline(level, candidate),
            Detail = BuildDetail(active),
        };
    }

    private static string BuildHeadline(WarningLevel level, AdapterInfo? candidate)
    {
        if (level == WarningLevel.Critical)
        {
            return candidate is not null
                ? "NETWORK CONFLICT — WI-FI IS ROUTING"
                : "NETWORK CONFLICT — TWO ACTIVE ROUTES";
        }

        return candidate is not null
            ? "WI-FI ENABLED"
            : "TWO NETWORK ADAPTERS ENABLED";
    }

    private static string BuildDetail(IReadOnlyList<AdapterInfo> active)
    {
        var parts = active.Select(a =>
        {
            var suffix = a.HasDefaultGateway
                ? " (gateway)"
                : a.OperStatus == AdapterOperStatus.Up ? " (connected)" : " (idle)";
            return a.Name + suffix;
        });

        return string.Join("   •   ", parts);
    }
}
