using WifiWarning.Core;
using Xunit;

namespace WifiWarning.Core.Tests;

public class SnoozeStateTests
{
    [Fact]
    public void IsInactiveInitially()
    {
        Assert.False(new SnoozeState(new FakeTimeProvider()).IsActive);
    }

    [Fact]
    public void BecomesActiveWhenSnoozed()
    {
        var snooze = new SnoozeState(new FakeTimeProvider());
        snooze.Snooze(TimeSpan.FromMinutes(15));

        Assert.True(snooze.IsActive);
        Assert.NotNull(snooze.Until);
    }

    [Fact]
    public void ExpiresAfterTheDuration()
    {
        var time = new FakeTimeProvider();
        var snooze = new SnoozeState(time);
        snooze.Snooze(TimeSpan.FromMinutes(15));

        time.Advance(TimeSpan.FromMinutes(14));
        Assert.True(snooze.IsActive);

        time.Advance(TimeSpan.FromMinutes(2));
        Assert.False(snooze.IsActive);
        Assert.Null(snooze.Until);
    }

    [Fact]
    public void ClearEndsTheSnoozeImmediately()
    {
        var snooze = new SnoozeState(new FakeTimeProvider());
        snooze.Snooze(TimeSpan.FromHours(1));

        snooze.Clear();

        Assert.False(snooze.IsActive);
    }

    [Fact]
    public void SnoozingAgainExtendsFromNow()
    {
        var time = new FakeTimeProvider();
        var snooze = new SnoozeState(time);
        snooze.Snooze(TimeSpan.FromMinutes(10));

        time.Advance(TimeSpan.FromMinutes(9));
        snooze.Snooze(TimeSpan.FromMinutes(10));
        time.Advance(TimeSpan.FromMinutes(5));

        Assert.True(snooze.IsActive);
    }
}
