using WifiWarning.Core;
using Xunit;

namespace WifiWarning.Core.Tests;

public class DiagnosticsReportTests
{
    private static string Build(params AdapterInfo[] adapters)
    {
        var config = new AppConfig();
        var result = new AdapterEvaluator(config).Evaluate(adapters);
        return DiagnosticsReport.Build(adapters, config, result);
    }

    [Fact]
    public void ListsEveryInterface_IncludingTheOnesThatWereFilteredOut()
    {
        // The whole value of the report is showing what was *excluded* and why, so a
        // filtered adapter still has to appear in the table.
        var report = Build(Adapters.Ethernet(), Adapters.Virtual(), Adapters.Loopback());

        Assert.Contains("Ethernet", report);
        Assert.Contains("vEthernet (Default Switch)", report);
        Assert.Contains("Loopback Pseudo-Interface 1", report);
    }

    [Fact]
    public void MarksCountedAdaptersDistinctlyFromIgnoredOnes()
    {
        var report = Build(Adapters.Ethernet(), Adapters.WiFi(), Adapters.Virtual());

        Assert.Contains("YES", report);
        Assert.Contains("Counted", report);
    }

    [Fact]
    public void ReportsTheVerdictAndHeadline()
    {
        var report = Build(Adapters.Ethernet(gateway: true), Adapters.WiFi(gateway: true));

        Assert.Contains("Current verdict: Critical", report);
        Assert.Contains("CONFLICT", report);
    }

    [Fact]
    public void ReportsAClearVerdictWithoutAHeadline()
    {
        var report = Build(Adapters.Ethernet());

        Assert.Contains("Current verdict: None", report);
        Assert.Contains("Counted toward the tally: 0", report);
    }

    [Fact]
    public void IncludesTheExclusionPatternsSoTheyCanBeEdited()
    {
        var report = Build(Adapters.Ethernet());

        Assert.Contains("Exclusion patterns in effect", report);
        Assert.Contains("Hyper-V", report);
    }

    [Fact]
    public void LongAdapterNamesAreTruncatedRatherThanBreakingTheColumns()
    {
        var longName = new string('X', 60);
        var report = Build(Adapters.Ethernet(longName));

        Assert.DoesNotContain(longName, report);
        Assert.Contains("XXXXX", report);
    }

    [Fact]
    public void HandlesAnEmptyInterfaceTable()
    {
        var report = Build();

        Assert.Contains("Current verdict: None", report);
    }
}
