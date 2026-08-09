using System.Diagnostics;

namespace WifiWarning.Core;

public interface IProcessProvider
{
    /// <summary>Names of running processes, without the .exe extension.</summary>
    IReadOnlyCollection<string> GetRunningProcessNames();
}

public sealed class SystemProcessProvider : IProcessProvider
{
    public IReadOnlyCollection<string> GetRunningProcessNames()
    {
        // Polling beats the WMI Win32_ProcessStartTrace event here: the event requires
        // elevation, and this app is intentionally unelevated until the user asks for the
        // disable action.
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var process in Process.GetProcesses())
        {
            try
            {
                names.Add(process.ProcessName);
            }
            catch (InvalidOperationException)
            {
                // Process exited between enumeration and read.
            }
            finally
            {
                process.Dispose();
            }
        }

        return names;
    }
}

/// <summary>
/// Detects the transition from "not running" to "running" for a set of watched process names.
/// </summary>
public sealed class ProcessLaunchDetector
{
    private readonly HashSet<string> _watched;
    private HashSet<string> _previous = new(StringComparer.OrdinalIgnoreCase);
    private bool _primed;

    public ProcessLaunchDetector(IEnumerable<string> watchedProcessNames)
    {
        _watched = new HashSet<string>(
            watchedProcessNames.Select(NormalizeName).Where(n => n.Length > 0),
            StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Feeds a snapshot of running processes and returns those watched processes that have
    /// just appeared.
    ///
    /// The first call only primes the baseline and reports nothing: if Lynx was already open
    /// when the monitor started, that is not a launch, and firing a modal dialog over a
    /// running race would be exactly the wrong behaviour. The persistent banner still covers
    /// that case.
    /// </summary>
    public IReadOnlyList<string> Poll(IReadOnlyCollection<string> runningProcessNames)
    {
        var running = new HashSet<string>(
            runningProcessNames.Select(NormalizeName), StringComparer.OrdinalIgnoreCase);

        if (!_primed)
        {
            _previous = running;
            _primed = true;
            return Array.Empty<string>();
        }

        var launched = _watched
            .Where(w => running.Contains(w) && !_previous.Contains(w))
            .ToList();

        _previous = running;
        return launched;
    }

    private static string NormalizeName(string name)
    {
        name = name.Trim();
        return name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            ? name[..^4]
            : name;
    }
}
