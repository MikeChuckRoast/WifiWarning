using WifiWarning.Core;
using Xunit;

namespace WifiWarning.Core.Tests;

public class ProcessLaunchDetectorTests
{
    private static ProcessLaunchDetector Detector(params string[] watched) =>
        new(watched.Length == 0 ? new[] { "Lynx" } : watched);

    [Fact]
    public void FirstPoll_ReportsNothingEvenWhenTheProcessIsAlreadyRunning()
    {
        // Starting the monitor mid-meet, with Lynx already open, must not throw a modal
        // dialog over a race in progress. The banner covers that case instead.
        var detector = Detector();

        Assert.Empty(detector.Poll(new[] { "Lynx", "explorer" }));
    }

    [Fact]
    public void ProcessAppearingAfterPriming_IsReported()
    {
        var detector = Detector();
        detector.Poll(new[] { "explorer" });

        Assert.Equal(new[] { "Lynx" }, detector.Poll(new[] { "explorer", "Lynx" }));
    }

    [Fact]
    public void ProcessStillRunning_IsNotReportedAgain()
    {
        var detector = Detector();
        detector.Poll(new[] { "explorer" });
        detector.Poll(new[] { "explorer", "Lynx" });

        Assert.Empty(detector.Poll(new[] { "explorer", "Lynx" }));
    }

    [Fact]
    public void RestartingTheProcess_IsReportedAgain()
    {
        var detector = Detector();
        detector.Poll(new[] { "explorer" });
        detector.Poll(new[] { "explorer", "Lynx" });
        detector.Poll(new[] { "explorer" });

        Assert.Equal(new[] { "Lynx" }, detector.Poll(new[] { "explorer", "Lynx" }));
    }

    [Fact]
    public void UnwatchedProcesses_AreIgnored()
    {
        var detector = Detector();
        detector.Poll(new[] { "explorer" });

        Assert.Empty(detector.Poll(new[] { "explorer", "notepad", "chrome" }));
    }

    [Fact]
    public void MatchingIsCaseInsensitive()
    {
        var detector = Detector("lynx");
        detector.Poll(Array.Empty<string>());

        Assert.Single(detector.Poll(new[] { "LYNX" }));
    }

    [Fact]
    public void ExeSuffixInConfig_IsNormalisedAway()
    {
        // Process.ProcessName never includes ".exe", but a user editing the config will
        // reasonably write "Lynx.exe".
        var detector = Detector("Lynx.exe");
        detector.Poll(Array.Empty<string>());

        Assert.Single(detector.Poll(new[] { "Lynx" }));
    }

    [Fact]
    public void ExeSuffixInRunningNames_IsNormalisedAway()
    {
        var detector = Detector("Lynx");
        detector.Poll(Array.Empty<string>());

        Assert.Single(detector.Poll(new[] { "Lynx.exe" }));
    }

    [Fact]
    public void MultipleWatchedProcesses_AreAllReported()
    {
        var detector = Detector("Lynx", "FinishLynx");
        detector.Poll(Array.Empty<string>());

        var launched = detector.Poll(new[] { "Lynx", "FinishLynx" });

        Assert.Equal(2, launched.Count);
        Assert.Contains("Lynx", launched);
        Assert.Contains("FinishLynx", launched);
    }

    [Fact]
    public void EmptyWatchList_NeverReports()
    {
        var detector = new ProcessLaunchDetector(new[] { "", "  " });
        detector.Poll(Array.Empty<string>());

        Assert.Empty(detector.Poll(new[] { "Lynx", "explorer" }));
    }
}
