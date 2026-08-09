using WifiWarning.Core;
using Xunit;

namespace WifiWarning.Core.Tests;

public class AppConfigTests : IDisposable
{
    private readonly string _directory =
        Path.Combine(Path.GetTempPath(), "wifiwarning-tests", Guid.NewGuid().ToString("N"));

    public AppConfigTests() => Directory.CreateDirectory(_directory);

    private string PathFor(string name) => Path.Combine(_directory, name);

    [Fact]
    public void MissingFile_WritesDefaultsToDisk()
    {
        var path = PathFor("new.json");

        var config = AppConfig.LoadOrCreate(path);

        Assert.True(File.Exists(path));
        Assert.Equal(path, config.LoadedFrom);
        Assert.Contains("Lynx", config.WatchedProcesses);
        Assert.Equal(BannerPosition.Bottom, config.BannerPosition);
    }

    [Fact]
    public void SettingsRoundTripThroughDisk()
    {
        var path = PathFor("roundtrip.json");
        var original = AppConfig.LoadOrCreate(path);
        original.BannerPosition = BannerPosition.Top;
        original.BannerHeight = 72;
        original.SnoozeMinutes = 45;
        original.BannerOnAllMonitors = true;
        original.WatchedProcesses = new List<string> { "Lynx", "FinishLynx" };
        original.Save();

        var reloaded = AppConfig.LoadOrCreate(path);

        Assert.Equal(BannerPosition.Top, reloaded.BannerPosition);
        Assert.Equal(72, reloaded.BannerHeight);
        Assert.Equal(45, reloaded.SnoozeMinutes);
        Assert.True(reloaded.BannerOnAllMonitors);
        Assert.Equal(new[] { "Lynx", "FinishLynx" }, reloaded.WatchedProcesses);
    }

    [Fact]
    public void EnumsAreWrittenAsReadableStrings()
    {
        var path = PathFor("enum.json");
        var config = AppConfig.LoadOrCreate(path);
        config.BannerPosition = BannerPosition.Top;
        config.Save();

        Assert.Contains("\"Top\"", File.ReadAllText(path));
    }

    [Fact]
    public void MalformedFile_FallsBackToDefaultsInsteadOfThrowing()
    {
        // A config the user broke by hand must not stop the warning from appearing —
        // silently running on defaults beats not running at all.
        var path = PathFor("broken.json");
        File.WriteAllText(path, "{ this is not json");

        var config = AppConfig.LoadOrCreate(path);

        Assert.Contains("Lynx", config.WatchedProcesses);
        Assert.Equal(46, config.BannerHeight);
    }

    [Fact]
    public void EmptyJsonFile_FallsBackToDefaults()
    {
        var path = PathFor("empty.json");
        File.WriteAllText(path, "null");

        var config = AppConfig.LoadOrCreate(path);

        Assert.NotEmpty(config.ExcludedAdapterPatterns);
    }

    [Fact]
    public void DefaultExclusions_CoverTheCommonVirtualAdapters()
    {
        var config = new AppConfig();

        Assert.Contains("Hyper-V", config.ExcludedAdapterPatterns);
        Assert.Contains("WSL", config.ExcludedAdapterPatterns);
        Assert.Contains("Bluetooth", config.ExcludedAdapterPatterns);
        Assert.Contains("Zscaler", config.ExcludedAdapterPatterns);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_directory, recursive: true);
        }
        catch (IOException)
        {
        }
    }
}
