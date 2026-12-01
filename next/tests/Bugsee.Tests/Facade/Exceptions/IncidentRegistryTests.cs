using System;
using System.Runtime.CompilerServices;
using BugseePlugin.Internal.Facade.Exceptions;
using Xunit;

namespace BugseePlugin.Tests.Facade.Exceptions;

/// <summary>Plan F4: one incident = one report, by object identity.</summary>
public class IncidentRegistryTests
{
    [Fact]
    public void TheFirstMarkWinsAndTheSecondOfTheSameKindLoses()
    {
        var registry = new IncidentRegistry();
        var ex = new InvalidOperationException();
        Assert.True(registry.TryMark(ex, IncidentKind.Unhandled));
        Assert.False(registry.TryMark(ex, IncidentKind.Unhandled));
    }

    [Fact]
    public void TheKindsAreIndependent()
    {
        var registry = new IncidentRegistry();
        var ex = new InvalidOperationException();
        Assert.True(registry.TryMark(ex, IncidentKind.Handled));
        Assert.True(registry.TryMark(ex, IncidentKind.Unhandled));
    }

    [Fact]
    public void IdentityNotEqualityDecides()
    {
        var registry = new IncidentRegistry();
        Assert.True(registry.TryMark(new InvalidOperationException("same"), IncidentKind.Handled));
        Assert.True(registry.TryMark(new InvalidOperationException("same"), IncidentKind.Handled));
    }

    [Fact]
    public void ARegisteredExceptionIsNotKeptAlive()
    {
        var registry = new IncidentRegistry();
        var weak = Mark(registry);
        for (var i = 0; i < 5 && weak.IsAlive; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }
        Assert.False(weak.IsAlive);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference Mark(IncidentRegistry registry)
    {
        var ex = new InvalidOperationException();
        registry.TryMark(ex, IncidentKind.Handled);
        return new WeakReference(ex);
    }

    [Fact]
    public void ManyThreadsMarkingTheSameExceptionYieldExactlyOneWinner()
    {
        var registry = new IncidentRegistry();
        var ex = new InvalidOperationException();
        var winners = 0;
        System.Threading.Tasks.Parallel.For(0, 64, _ =>
        {
            if (registry.TryMark(ex, IncidentKind.Unhandled)) System.Threading.Interlocked.Increment(ref winners);
        });
        Assert.Equal(1, winners);
    }
}
