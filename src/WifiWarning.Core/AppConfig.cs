using System.Text.Json;
using System.Text.Json.Serialization;

namespace WifiWarning.Core;

public enum BannerPosition
{
    Bottom,
    Top,
}

/// <summary>
/// User-editable settings, stored as JSON next to the executable so they can be tweaked
/// without a rebuild — the exclusion list in particular usually needs one pass of tuning
/// against whatever adapters a given machine actually enumerates.
/// </summary>
public sealed class AppConfig
{
    /// <summary>
    /// Adapters whose name or description matches any of these (case-insensitive substring)
    /// never count toward the active-adapter tally. The <see cref="AdapterInfo.IsPhysical"/>
    /// flag already removes most virtual adapters; this is the escape hatch for the rest.
    /// </summary>
    public List<string> ExcludedAdapterPatterns { get; set; } = new()
    {
        "Hyper-V",
        "vEthernet",
        "WSL",
        "VirtualBox",
        "VMware",
        "TAP-Windows",
        "TAP-NordVPN",
        "WireGuard",
        "OpenVPN",
        // Zscaler installs an "Ethernet 2" adapter that sits admin-enabled permanently. The
        // IsPhysical flag already filters it, but a corporate agent update could change that
        // and a false warning during a meet is worse than a redundant pattern here.
        "Zscaler",
        "Bluetooth",
        "Loopback",
        "Npcap",
        "Pseudo-Interface",
    };

    /// <summary>Process names (without .exe) whose launch triggers the modal pre-flight prompt.</summary>
    public List<string> WatchedProcesses { get; set; } = new() { "Lynx" };

    public BannerPosition BannerPosition { get; set; } = BannerPosition.Bottom;

    /// <summary>Show the banner on every monitor rather than only the primary one.</summary>
    public bool BannerOnAllMonitors { get; set; }

    public int BannerHeight { get; set; } = 46;

    /// <summary>Safety-net poll interval for adapter state, in addition to NetworkChange events.</summary>
    public int AdapterPollSeconds { get; set; } = 3;

    /// <summary>Poll interval for watched-process launch detection.</summary>
    public int ProcessPollSeconds { get; set; } = 2;

    /// <summary>How long the tray "Snooze" menu item hides the banner for.</summary>
    public int SnoozeMinutes { get; set; } = 15;

    [JsonIgnore]
    public string? LoadedFrom { get; private set; }

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public static string DefaultPath =>
        Path.Combine(AppContext.BaseDirectory, "wifiwarning.config.json");

    /// <summary>
    /// Loads config from <paramref name="path"/>, writing a default file if none exists.
    /// A malformed or unreadable file falls back to defaults rather than blocking startup —
    /// a warning app that refuses to start is worse than one using stock settings.
    /// </summary>
    public static AppConfig LoadOrCreate(string? path = null)
    {
        path ??= DefaultPath;

        try
        {
            if (File.Exists(path))
            {
                var loaded = JsonSerializer.Deserialize<AppConfig>(
                    File.ReadAllText(path), SerializerOptions);
                if (loaded is not null)
                {
                    loaded.LoadedFrom = path;
                    return loaded;
                }
            }
            else
            {
                var fresh = new AppConfig { LoadedFrom = path };
                fresh.Save(path);
                return fresh;
            }
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            // Fall through to defaults.
        }

        return new AppConfig { LoadedFrom = path };
    }

    public void Save(string? path = null)
    {
        path ??= LoadedFrom ?? DefaultPath;
        File.WriteAllText(path, JsonSerializer.Serialize(this, SerializerOptions));
    }
}
