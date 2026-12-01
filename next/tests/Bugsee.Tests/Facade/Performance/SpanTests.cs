using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Tests.Facade.Data;
using Xunit;

namespace BugseePlugin.Tests.Facade.Performance;

/// <summary>Plan J1: transactions and spans; open question 8 (AsyncLocal active span, explicit parents).</summary>
public class SpanTests
{
    [Fact]
    public void StartTransactionForwardsNameOperationAndACopyOfTheValidAttributes()
    {
        var fake = new FakePerformance();
        var attributes = new Dictionary<string, object> { ["plan"] = "pro", ["n"] = 2 };
        using (P3Runtime.With(performance: fake))
        {
            var tx = Bugsee.StartTransaction("checkout", "ui.load", attributes);
            Assert.Equal(new[] { "StartTransaction(checkout,ui.load)" }, fake.Calls);
            Assert.Equal("checkout", tx.Name);
            Assert.Equal("ui.load", tx.Operation);
            Assert.False(tx.IsFinished);
            Assert.NotSame(attributes, fake.LastTransactionAttributes);
            Assert.Equal("pro", fake.LastTransactionAttributes!["plan"]);
            attributes["plan"] = "changed";
            Assert.Equal("pro", fake.LastTransactionAttributes["plan"]);
        }
    }

    [Theory]
    [InlineData(null, "op", "'name'")]
    [InlineData("", "op", "'name'")]
    [InlineData("n", null, "'operation'")]
    [InlineData("n", "", "'operation'")]
    public void StartTransactionWithABadNameOrOperationRecordsNothingAndNeverReturnsNull(string? name, string? operation, string parameter)
    {
        using var log = FacadeDiagnostics.Capture();
        var fake = new FakePerformance();
        using (P3Runtime.With(performance: fake))
        {
            var tx = Bugsee.StartTransaction(name!, operation!);
            Assert.NotNull(tx);
            Assert.True(tx.IsFinished);
            tx.SetName("x").SetAttribute("k", 1).SetStatus(BugseeSpanStatus.Ok);
            Assert.True(tx.StartChild("c").IsFinished);
            tx.Finish();
            tx.Dispose();
            Assert.Null(Bugsee.GetActiveSpan());
        }
        Assert.Empty(fake.Calls);
        Assert.Contains(parameter, Assert.Single(log.Messages));
    }

    [Fact]
    public void InvalidAttributeEntriesAreDroppedWithOneWarningThatNamesNoKey()
    {
        using var log = FacadeDiagnostics.Capture();
        var fake = new FakePerformance();
        using (P3Runtime.With(performance: fake))
        {
            Bugsee.StartTransaction("t", "o", new Dictionary<string, object> { ["good"] = 1, ["USER-KEY-5"] = double.NaN, [""] = 2 });
            Assert.Equal(new[] { "good" }, fake.LastTransactionAttributes!.Keys);
        }
        var line = Assert.Single(log.Messages);
        Assert.Contains("'attributes'", line);
        Assert.DoesNotContain("USER-KEY-5", line);
    }

    [Fact]
    public void StartSpanWithoutAnActiveSpanAsksNativeForARootSpan()
    {
        var fake = new FakePerformance();
        using (P3Runtime.With(performance: fake))
        {
            var span = Bugsee.StartSpan("db.query", "select");
            Assert.Equal(new[] { "StartSpan(db.query,select)" }, fake.Calls);
            Assert.Equal(("db.query", "select"), (span.Operation, span.Description));
            Assert.False(span.IsFinished);
        }
    }

    [Fact]
    public void StartSpanUnderAnActiveSpanPassesTheParentExplicitly()
    {
        var fake = new FakePerformance();
        using (P3Runtime.With(performance: fake))
        {
            Bugsee.StartTransaction("t", "o");
            Bugsee.StartSpan("child");
            Bugsee.StartSpan("grandchild");
            Assert.Equal(
                new[] { "StartTransaction(t,o)", "StartChild(1,child,)", "StartChild(2,grandchild,)" },
                fake.Calls);
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void StartSpanWithoutAnOperationRecordsNothing(string? operation)
    {
        using var log = FacadeDiagnostics.Capture();
        var fake = new FakePerformance();
        using (P3Runtime.With(performance: fake))
        {
            var span = Bugsee.StartSpan(operation!);
            Assert.True(span.IsFinished);
            Assert.Null(Bugsee.GetActiveSpan());
        }
        Assert.Empty(fake.Calls);
        Assert.Contains("'operation'", Assert.Single(log.Messages));
    }

    [Fact]
    public void StartChildUsesTheExplicitParentAndDoesNotBecomeActive()
    {
        var fake = new FakePerformance();
        using (P3Runtime.With(performance: fake))
        {
            var tx = Bugsee.StartTransaction("t", "o");
            var child = tx.StartChild("c", "d");
            Assert.Equal("StartChild(1,c,d)", fake.Calls[^1]);
            Assert.Equal(("c", "d"), (child.Operation, child.Description));
            Assert.Same(tx, Bugsee.GetActiveSpan());
        }
    }

    [Fact]
    public void StartChildOnAFinishedOrBadArgumentIsANoOpSpan()
    {
        using var log = FacadeDiagnostics.Capture();
        var fake = new FakePerformance();
        using (P3Runtime.With(performance: fake))
        {
            var tx = Bugsee.StartTransaction("t", "o");
            Assert.True(tx.StartChild("").IsFinished);
            Assert.True(tx.StartChild(null!).IsFinished);
            tx.Finish();
            var count = fake.Calls.Count;
            Assert.True(tx.StartChild("late").IsFinished);
            Assert.Equal(count, fake.Calls.Count);
        }
        Assert.Equal(2, log.Messages.Count);
    }

    [Fact]
    public void TheActiveSpanIsTheMostRecentUnfinishedOneThenItsAncestors()
    {
        var fake = new FakePerformance();
        using (P3Runtime.With(performance: fake))
        {
            Assert.Null(Bugsee.GetActiveSpan());
            var tx = Bugsee.StartTransaction("t", "o");
            Assert.Same(tx, Bugsee.GetActiveSpan());
            var a = Bugsee.StartSpan("a");
            Assert.Same(a, Bugsee.GetActiveSpan());
            var b = Bugsee.StartSpan("b");
            Assert.Same(b, Bugsee.GetActiveSpan());
            b.Finish();
            Assert.Same(a, Bugsee.GetActiveSpan());
            a.Finish();
            Assert.Same(tx, Bugsee.GetActiveSpan());
            tx.Finish();
            Assert.Null(Bugsee.GetActiveSpan());
        }
    }

    [Fact]
    public async Task TheActiveSpanSurvivesAnAwaitThatChangesTheThread()
    {
        var fake = new FakePerformance();
        using (P3Runtime.With(performance: fake))
        {
            var span = Bugsee.StartSpan("work");
            var before = Environment.CurrentManagedThreadId;
            await Task.Run(() => System.Threading.Thread.Sleep(5));
            await Task.Yield();
            Assert.Same(span, Bugsee.GetActiveSpan());
            Assert.DoesNotContain(fake.Calls, c => c.StartsWith("GetActive", StringComparison.Ordinal));
            _ = before;
        }
    }

    [Fact]
    public async Task ASpanStartedInAChildFlowDoesNotLeakBackAndAChildFlowInheritsTheParent()
    {
        var fake = new FakePerformance();
        using (P3Runtime.With(performance: fake))
        {
            var parent = Bugsee.StartSpan("parent");
            IBugseeSpan? seenInChild = null;
            IBugseeSpan? startedInChild = null;
            await Task.Run(() =>
            {
                seenInChild = Bugsee.GetActiveSpan();
                startedInChild = Bugsee.StartSpan("in-child");
                Assert.Same(startedInChild, Bugsee.GetActiveSpan());
            });
            Assert.Same(parent, seenInChild);
            Assert.Same(parent, Bugsee.GetActiveSpan());
            Assert.Contains("StartChild(1,in-child,)", fake.Calls);
        }
    }

    [Fact]
    public async Task ParallelFlowsKeepTheirOwnActiveSpan()
    {
        var fake = new FakePerformance();
        using (P3Runtime.With(performance: fake))
        {
            var results = await Task.WhenAll(Enumerable.Range(0, 20).Select(i => Task.Run(async () =>
            {
                var mine = Bugsee.StartSpan("flow-" + i);
                await Task.Delay(1);
                await Task.Yield();
                return ReferenceEquals(mine, Bugsee.GetActiveSpan());
            })));
            Assert.All(results, Assert.True);
        }
    }

    [Fact]
    public void SettersForwardWithTheHandleAndChain()
    {
        var fake = new FakePerformance();
        using (P3Runtime.With(performance: fake))
        {
            var span = Bugsee.StartSpan("s");
            var chained = span.SetName("n").SetDescription("d").SetAttribute("k", "v").SetStatus(BugseeSpanStatus.Error);
            Assert.Same(span, chained);
            Assert.Equal(
                new[] { "SetName(1,n)", "SetDescription(1,d)", "SetAttribute(1,k,v)", "SetStatus(1,Error)" },
                fake.Calls.Skip(1));
            Assert.Equal(("n", "d"), (span.Name, span.Description));
            span.SetDescription(null);
            Assert.Null(span.Description);
        }
    }

    [Fact]
    public void BadSetterArgumentsAreIgnoredWithAWarningThatNamesTheParameter()
    {
        using var log = FacadeDiagnostics.Capture();
        var fake = new FakePerformance();
        using (P3Runtime.With(performance: fake))
        {
            var span = Bugsee.StartSpan("s");
            span.SetName("").SetName(null!);
            span.SetAttribute("", 1).SetAttribute("k", double.NaN).SetAttribute("k", new object()).SetAttribute(null!, 1);
            span.SetStatus((BugseeSpanStatus)77);
            Assert.Single(fake.Calls);
            Assert.Null(span.Name);
        }
        Assert.Equal(7, log.Messages.Count);
        Assert.Contains("'name'", log.Messages[0]);
        Assert.Contains("'key'", log.Messages[2]);
        Assert.Contains("'value'", log.Messages[3]);
        Assert.Contains("'status'", log.Messages[6]);
    }

    [Fact]
    public void FinishForwardsTheStatusOnceAndDisposeFinishes()
    {
        var fake = new FakePerformance();
        using (P3Runtime.With(performance: fake))
        {
            var span = Bugsee.StartSpan("s");
            span.Finish(BugseeSpanStatus.Cancelled);
            span.Finish(BugseeSpanStatus.Ok);
            span.Dispose();
            Assert.True(span.IsFinished);
            Assert.Equal(new[] { "Finish(1,Cancelled)" }, fake.Calls.Where(c => c.StartsWith("Finish", StringComparison.Ordinal)));

            using (var scoped = Bugsee.StartSpan("scoped"))
            {
                Assert.False(scoped.IsFinished);
            }
            Assert.Equal("Finish(2,-)", fake.Calls[^1]);
        }
    }

    [Fact]
    public void AnUndefinedFinishStatusFinishesWithoutOne()
    {
        using var log = FacadeDiagnostics.Capture();
        var fake = new FakePerformance();
        using (P3Runtime.With(performance: fake))
        {
            var span = Bugsee.StartSpan("s");
            span.Finish((BugseeSpanStatus)99);
            Assert.Equal("Finish(1,-)", fake.Calls[^1]);
            Assert.True(span.IsFinished);
        }
        Assert.Contains("'status'", Assert.Single(log.Messages));
    }

    [Fact]
    public void AfterFinishEveryChangeIsIgnored()
    {
        var fake = new FakePerformance();
        using (P3Runtime.With(performance: fake))
        {
            var span = Bugsee.StartSpan("s");
            span.Finish();
            var count = fake.Calls.Count;
            span.SetName("n").SetDescription("d").SetAttribute("k", 1).SetStatus(BugseeSpanStatus.Ok);
            Assert.Equal(count, fake.Calls.Count);
            Assert.Null(span.Name);
        }
    }

    [Fact]
    public void ConcurrentFinishCrossesToNativeExactlyOnce()
    {
        var fake = new FakePerformance();
        using (P3Runtime.With(performance: fake))
        {
            var span = Bugsee.StartSpan("s");
            Parallel.For(0, 64, _ => span.Finish());
            Assert.Single(fake.Calls, c => c.StartsWith("Finish", StringComparison.Ordinal));
        }
    }

    [Fact]
    public void FinishingAParentReleasesItsUnfinishedChildrenWithoutANativeCallForThem()
    {
        var fake = new FakePerformance();
        using (P3Runtime.With(performance: fake))
        {
            var parent = Bugsee.StartTransaction("t", "o");
            var child = parent.StartChild("c");
            var grandchild = child.StartChild("g");
            var done = parent.StartChild("done");
            done.Finish();
            parent.Finish();
            Assert.True(child.IsFinished);
            Assert.True(grandchild.IsFinished);
            var finishes = fake.Calls.Where(c => c.StartsWith("Finish", StringComparison.Ordinal)).ToArray();
            Assert.Equal(new[] { "Finish(4,-)", "Finish(1,-)" }, finishes);
            var count = fake.Calls.Count;
            child.SetName("x").Finish();
            grandchild.SetAttribute("k", 1).Finish();
            Assert.Equal(count, fake.Calls.Count);
            Assert.Null(Bugsee.GetActiveSpan());
        }
    }

    [Fact]
    public void ASpanWhoseNativeHandleIsNullIsKeptManagedOnlyAndNeverCallsNative()
    {
        var fake = new FakePerformance { ReturnNull = true };
        using (P3Runtime.With(performance: fake))
        {
            var tx = Bugsee.StartTransaction("t", "o");
            var child = Bugsee.StartSpan("c");
            Assert.Same(child, Bugsee.GetActiveSpan());
            child.SetName("n").SetAttribute("k", 1).Finish();
            tx.SetStatus(BugseeSpanStatus.Ok).Finish();
            Assert.True(child.IsFinished);
            Assert.True(tx.IsFinished);
            Assert.Equal(new[] { "StartTransaction(t,o)", "StartSpan(c,)" }, fake.Calls);
        }
    }

    [Fact]
    public void ASessionChangeInvalidatesEverySpanOfTheOldSession()
    {
        var fake = new FakePerformance();
        using (P3Runtime.With(performance: fake))
        {
            var tx = Bugsee.StartTransaction("t", "o");
            var span = Bugsee.StartSpan("s");
            fake.SessionId++;
            Assert.True(tx.IsFinished);
            Assert.True(span.IsFinished);
            Assert.Null(Bugsee.GetActiveSpan());
            var count = fake.Calls.Count;
            span.SetName("n").Finish();
            tx.SetAttribute("k", 1).Finish();
            Assert.True(tx.StartChild("c").IsFinished);
            Assert.Equal(count, fake.Calls.Count);
            Assert.False(Bugsee.StartSpan("new-session").IsFinished);
        }
    }

    [Fact]
    public void AFinishedSpansNativeHandleIsReleased()
    {
        var fake = new FakePerformance();
        using (P3Runtime.With(performance: fake))
        {
            var (span, weak) = StartAndFinishKeepingOnlyAWeakHandle(fake);
            for (var i = 0; i < 3; i++)
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
            }
            Assert.NotNull(span);
            Assert.False(weak.IsAlive, "a finished span still holds its native handle");
        }
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static (IBugseeSpan, WeakReference) StartAndFinishKeepingOnlyAWeakHandle(FakePerformance fake)
    {
        var span = Bugsee.StartSpan("s");
        var handle = fake.TakeLastHandle()!;
        var weak = new WeakReference(handle);
        span.Finish();
        return (span, weak);
    }

    [Fact]
    public void ANativeFailureNeverReachesTheAppKeepsAManagedSpanAndNeverLeaksItsText()
    {
        using var log = FacadeDiagnostics.Capture();
        var fake = new FakePerformance { Throws = true };
        using (P3Runtime.With(performance: fake))
        {
            var tx = Bugsee.StartTransaction("t", "o");
            var span = Bugsee.StartSpan("s");
            Assert.NotNull(tx);
            Assert.NotNull(span);
            Assert.Same(span, Bugsee.GetActiveSpan());
            span.SetName("n").Finish();
            Assert.True(span.IsFinished);
        }
        Assert.NotEmpty(log.Messages);
        Assert.All(log.Messages, m => Assert.DoesNotContain("SECRET", m));
    }

    [Fact]
    public void ANativeStartThatThrowsStillGivesAManagedSpanWithItsNameAndOperation()
    {
        using var log = FacadeDiagnostics.Capture();
        var fake = new FakePerformance { Throws = true };
        using (P3Runtime.With(performance: fake))
        {
            var tx = Bugsee.StartTransaction("t", "o");
            Assert.Equal(("t", "o", false), (tx.Name, tx.Operation, tx.IsFinished));
            var span = Bugsee.StartSpan("s");
            Assert.Equal(("s", false), (span.Operation, span.IsFinished));
        }
        Assert.All(log.Messages, m => Assert.DoesNotContain("SECRET", m));
    }

    [Fact]
    public void ARootSpanWhoseNativeStartThrowsIsStillAManagedSpan()
    {
        using var log = FacadeDiagnostics.Capture();
        var fake = new FakePerformance { Throws = true };
        using (P3Runtime.With(performance: fake))
        {
            var span = Bugsee.StartSpan("s", "d");
            Assert.Equal(("s", "d", false), (span.Operation, span.Description, span.IsFinished));
            Assert.Same(span, Bugsee.GetActiveSpan());
        }
        Assert.Single(log.Messages);
        Assert.DoesNotContain("SECRET", log.Messages[0]);
    }

    [Fact]
    public void ASessionReadThatThrowsFailsClosedWithoutThrowingOrLeakingItsText()
    {
        using var log = FacadeDiagnostics.Capture();
        var fake = new FakePerformance { ThrowOnSession = true };
        using (P3Runtime.With(performance: fake))
        {
            var tx = Bugsee.StartTransaction("t", "o");
            Assert.Equal("t", tx.Name);
            Assert.True(tx.IsFinished);
            Assert.Equal("s", Bugsee.StartSpan("s").Operation);
            Assert.Null(Bugsee.GetActiveSpan());
            Assert.True(tx.StartChild("c").IsFinished);
            tx.SetName("n").Finish();
        }
        Assert.NotEmpty(log.Messages);
        Assert.All(log.Messages, m => Assert.DoesNotContain("SECRET", m));
    }

    [Fact]
    public void NativeCallsOnAStartedSpanThatThrowNeverReachTheApp()
    {
        using var log = FacadeDiagnostics.Capture();
        var fake = new FakePerformance();
        using (P3Runtime.With(performance: fake))
        {
            var span = Bugsee.StartSpan("s");
            fake.Throws = true;
            span.SetName("n").SetDescription("d").SetAttribute("k", 1).SetStatus(BugseeSpanStatus.Error);
            var child = span.StartChild("c");
            Assert.Equal("c", child.Operation);
            Assert.False(child.IsFinished);
            child.Finish(BugseeSpanStatus.Ok);
            span.Finish();
            Assert.True(span.IsFinished);
            Assert.True(child.IsFinished);
        }
        Assert.NotEmpty(log.Messages);
        Assert.All(log.Messages, m => Assert.DoesNotContain("SECRET", m));
    }

    [Theory]
    [InlineData("StartTransaction")]
    [InlineData("StartSpan")]
    public void WithoutANativeSdkEachStartWarnsOnce(string member)
    {
        using var log = FacadeDiagnostics.Capture();
        using (P3Runtime.With(platform: null))
        {
            if (member == "StartTransaction")
            {
                Bugsee.StartTransaction("t", "o");
            }
            else
            {
                Bugsee.StartSpan("s");
            }
        }
        var line = Assert.Single(log.Messages);
        Assert.Contains("no native Bugsee SDK", line);
        Assert.Contains(member, line);
    }

    [Fact]
    public void AloneSurrogateIsReplacedInEveryStringThatCrossesToNative()
    {
        var fake = new FakePerformance();
        using (P3Runtime.With(performance: fake))
        {
            var root = Bugsee.StartSpan("r\uD800", "q\uDC00");
            Assert.Equal(("r\uFFFD", "q\uFFFD"), (root.Operation, root.Description));
            Assert.Equal("StartSpan(r\uFFFD,q\uFFFD)", fake.Calls[0]);
            var tx = Bugsee.StartTransaction("n\uD800", "o\uDC00", new Dictionary<string, object> { ["k\uD800"] = "v\uDC00" });
            Assert.Equal(("n\uFFFD", "o\uFFFD"), (tx.Name, tx.Operation));
            Assert.Equal("v\uFFFD", fake.LastTransactionAttributes!["k\uFFFD"]);
            var span = Bugsee.StartSpan("s\uD800", "d\uDC00");
            Assert.Equal(("s\uFFFD", "d\uFFFD"), (span.Operation, span.Description));
            span.SetName("a\uD800").SetDescription("b\uDC00").SetAttribute("k\uD800", "v\uD800");
            var child = span.StartChild("c\uD800", "e\uDC00");
            Assert.Equal(("c\uFFFD", "e\uFFFD"), (child.Operation, child.Description));
            Assert.Equal(("a\uFFFD", "b\uFFFD"), (span.Name, span.Description));
        }
        Assert.Contains(fake.Calls, c => c == "SetAttribute(3,k\uFFFD,v\uFFFD)");
    }

    [Fact]
    public void AChildReleasedByItsParentAlsoReleasesItsNativeHandle()
    {
        var fake = new FakePerformance();
        using (P3Runtime.With(performance: fake))
        {
            var (child, weak) = StartParentAndChildThenFinishParent(fake);
            for (var i = 0; i < 3; i++)
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
            }
            Assert.True(child.IsFinished);
            Assert.False(weak.IsAlive, "a released child still holds its native handle");
            GC.KeepAlive(child);
        }
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static (IBugseeSpan, WeakReference) StartParentAndChildThenFinishParent(FakePerformance fake)
    {
        var parent = Bugsee.StartTransaction("t", "o");
        var child = parent.StartChild("c");
        var weak = new WeakReference(fake.TakeLastHandle());
        parent.Finish();
        return (child, weak);
    }

    [Fact]
    public void AFinishedChildIsNotRetainedByItsParent()
    {
        var fake = new FakePerformance();
        using (P3Runtime.With(performance: fake))
        {
            var parent = Bugsee.StartTransaction("t", "o");
            var weak = StartAndFinishAChild(parent);
            for (var i = 0; i < 3; i++)
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
            }
            Assert.False(weak.IsAlive, "the parent still references a finished child");
            GC.KeepAlive(parent);
        }
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static WeakReference StartAndFinishAChild(IBugseeSpan parent)
    {
        var child = parent.StartChild("c");
        child.Finish();
        return new WeakReference(child);
    }

    [Fact]
    public void WithoutANativeSdkSpansTrackTheirOwnStateAndRecordNothing()
    {
        using var log = FacadeDiagnostics.Capture();
        using (P3Runtime.With(platform: null))
        {
            var tx = Bugsee.StartTransaction("t", "o");
            var span = Bugsee.StartSpan("s");
            Assert.Same(span, Bugsee.GetActiveSpan());
            Assert.False(span.IsFinished);
            span.Finish();
            Assert.True(span.IsFinished);
            Assert.Same(tx, Bugsee.GetActiveSpan());
        }
        Assert.Contains("no native Bugsee SDK", Assert.Single(log.Messages));
    }

    [Fact]
    public void TheInstanceFormForwardsAndSharesTheActiveSpan()
    {
        var fake = new FakePerformance();
        using (P3Runtime.With(performance: fake))
        {
            var instance = Bugsee.GetInstance();
            var tx = instance.StartTransaction("t", "o");
            var span = instance.StartSpan("s", "d");
            Assert.Same(span, instance.GetActiveSpan());
            Assert.Same(span, Bugsee.GetActiveSpan());
            Assert.NotSame(tx, span);
        }
    }
}
