using System.Runtime.InteropServices;
using WifiWarning.Core;
using WifiWarning.Core.Native;
using Xunit;

namespace WifiWarning.Core.Tests;

/// <summary>
/// These touch the real machine. They assert only things that hold on any Windows box,
/// because the point is to catch a broken P/Invoke — the failure mode that produces
/// plausible-looking garbage rather than an exception.
/// </summary>
public class IfTable2AdapterProviderTests
{
    [Fact]
    public void Mib_If_Row2_MarshalsToTheDocumentedSize()
    {
        // A field added, reordered, or mis-sized shifts every subsequent field. Nothing
        // would throw; adapters would just report nonsense statuses. This is the guard.
        Assert.Equal(1352, Marshal.SizeOf<NativeMethods.MIB_IF_ROW2>());
    }

    [Fact]
    public void EnumeratesAdaptersFromTheLiveInterfaceTable()
    {
        var adapters = new IfTable2AdapterProvider().GetAdapters();

        Assert.NotEmpty(adapters);
    }

    [Fact]
    public void EveryAdapterHasANonEmptyName()
    {
        // The two ByValTStr fields are the most fragile part of the layout; blank or
        // mojibake names are how a bad offset shows up first.
        var adapters = new IfTable2AdapterProvider().GetAdapters();

        Assert.All(adapters, a => Assert.False(string.IsNullOrWhiteSpace(a.Name)));
    }

    [Fact]
    public void StatusesFallInsideTheKnownEnumRanges()
    {
        var adapters = new IfTable2AdapterProvider().GetAdapters();

        Assert.All(adapters, a =>
        {
            Assert.True(Enum.IsDefined(a.AdminStatus), $"{a.Name} admin={a.AdminStatus}");
            Assert.True(Enum.IsDefined(a.OperStatus), $"{a.Name} oper={a.OperStatus}");
            Assert.True(Enum.IsDefined(a.Media), $"{a.Name} media={a.Media}");
        });
    }

    [Fact]
    public void TheLoopbackInterfaceIsPresentAndClassified()
    {
        // Every Windows machine has one, so this is a safe fixed point to assert against.
        var adapters = new IfTable2AdapterProvider().GetAdapters();

        Assert.Contains(adapters, a => a.Media == AdapterMedia.Loopback);
    }

    [Fact]
    public void LoopbackIsNeverCountable()
    {
        var evaluator = new AdapterEvaluator(new AppConfig());
        var adapters = new IfTable2AdapterProvider().GetAdapters();

        Assert.All(
            adapters.Where(a => a.Media == AdapterMedia.Loopback),
            a => Assert.False(evaluator.IsCountable(a)));
    }

    [Fact]
    public void RepeatedReadsAreStable()
    {
        // Guards the FreeMibTable path and the offset arithmetic across the row array.
        var provider = new IfTable2AdapterProvider();

        var first = provider.GetAdapters().Select(a => a.Luid).OrderBy(l => l).ToList();
        var second = provider.GetAdapters().Select(a => a.Luid).OrderBy(l => l).ToList();

        Assert.Equal(first, second);
    }
}
