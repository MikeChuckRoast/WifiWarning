namespace WifiWarning.Core;

/// <summary>
/// Collapses a stream of evaluations into "did anything the user would notice change?".
///
/// Both the poll timer and the NetworkChange events fire far more often than the state
/// actually changes, and the banner must not flicker or re-animate on every tick. Record
/// equality is no help here because <see cref="EvaluationResult.ActiveAdapters"/> is a list
/// compared by reference, so the comparison is done on an explicit signature instead.
/// </summary>
public sealed class WarningStateTracker
{
    private string? _signature;

    public EvaluationResult Current { get; private set; } = EvaluationResult.Clear;

    /// <summary>Returns true when <paramref name="next"/> differs from the last accepted state.</summary>
    public bool TryUpdate(EvaluationResult next)
    {
        var signature = Signature(next);
        if (signature == _signature)
        {
            return false;
        }

        _signature = signature;
        Current = next;
        return true;
    }

    public static string Signature(EvaluationResult result)
    {
        if (result.Level == WarningLevel.None)
        {
            return "none";
        }

        var adapters = result.ActiveAdapters
            .Select(a => $"{a.Name}|{a.OperStatus}|{(a.HasDefaultGateway ? 'g' : '-')}")
            .OrderBy(s => s, StringComparer.Ordinal);

        return $"{result.Level}:{string.Join(';', adapters)}";
    }
}
