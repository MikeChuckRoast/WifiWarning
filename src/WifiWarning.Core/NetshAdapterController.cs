using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.Versioning;

namespace WifiWarning.Core;

/// <summary>
/// Disables an adapter by shelling out to an elevated netsh.
///
/// The app itself deliberately runs unelevated: marking it requireAdministrator would mean a
/// UAC prompt on every boot, which is hostile for something that autostarts. Instead the
/// prompt appears only at the moment the user clicks "Disable Wi-Fi" — the one action that
/// genuinely needs the rights.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class NetshAdapterController : IAdapterController
{
    private const int ErrorCancelled = 1223;

    public bool TryDisable(AdapterInfo adapter, out string? error)
    {
        error = null;

        // The name is interpolated into a command line, so refuse anything that could break
        // out of the quoting. Real adapter aliases never contain quotes.
        if (string.IsNullOrWhiteSpace(adapter.Name) || adapter.Name.Contains('"'))
        {
            error = $"Adapter name '{adapter.Name}' cannot be used safely.";
            return false;
        }

        var psi = new ProcessStartInfo
        {
            FileName = "netsh",
            Arguments = $"interface set interface name=\"{adapter.Name}\" admin=disable",
            UseShellExecute = true,
            Verb = "runas",
            WindowStyle = ProcessWindowStyle.Hidden,
        };

        try
        {
            using var process = Process.Start(psi);
            if (process is null)
            {
                error = "Could not start netsh.";
                return false;
            }

            process.WaitForExit(15_000);

            if (!process.HasExited)
            {
                error = "netsh did not finish in time.";
                return false;
            }

            if (process.ExitCode != 0)
            {
                error = $"netsh exited with code {process.ExitCode}.";
                return false;
            }

            return true;
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == ErrorCancelled)
        {
            error = "Administrator permission was declined.";
            return false;
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            error = ex.Message;
            return false;
        }
    }
}
