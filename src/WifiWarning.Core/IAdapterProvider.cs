namespace WifiWarning.Core;

/// <summary>Source of adapter snapshots. Swapped for a fake in tests.</summary>
public interface IAdapterProvider
{
    IReadOnlyList<AdapterInfo> GetAdapters();
}

/// <summary>Performs the privileged act of disabling an adapter.</summary>
public interface IAdapterController
{
    /// <summary>
    /// Requests that <paramref name="adapter"/> be disabled. Returns false when the user
    /// declined the elevation prompt or the operation failed; <paramref name="error"/>
    /// then carries something worth showing.
    /// </summary>
    bool TryDisable(AdapterInfo adapter, out string? error);
}
