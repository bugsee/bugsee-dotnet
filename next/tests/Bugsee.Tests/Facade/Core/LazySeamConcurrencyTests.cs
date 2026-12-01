using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using BugseePlugin.Internal.Facade.Core;
using Xunit;

namespace BugseePlugin.Tests.Facade.Core;

/// <summary>Design rule 6: the lazy seam properties must hand every concurrent first caller the same stateful instance.</summary>
public class LazySeamConcurrencyTests
{
    private const int Threads = 8;
    private const int Rounds = 500;

    private static void AssertSingle<T>(Func<FacadeRuntime, T> get, Func<FacadeRuntime, int> calls) where T : class
    {
        for (var i = 0; i < Rounds; i++)
        {
            var rt = new FacadeRuntime(new FakeNativeCore(null));
            using var barrier = new Barrier(Threads);
            var got = Enumerable.Range(0, Threads)
                .Select(_ => Task.Factory.StartNew(() => { barrier.SignalAndWait(); return get(rt); }, TaskCreationOptions.LongRunning))
                .ToArray().Select(t => t.Result).ToArray();
            Assert.All(got, g => Assert.Same(got[0], g));
            // The native seam constructors have side effects (lifecycle subscription), so the factory must run exactly once.
            Assert.Equal(1, calls(rt));
        }
    }

    [Fact]
    public void ConcurrentFirstAccessToDataYieldsOneInstance() => AssertSingle(r => r.Data, r => r.DataFactoryCalls);

    [Fact]
    public void ConcurrentFirstAccessToPrivacyYieldsOneInstance() => AssertSingle(r => r.Privacy, r => r.PrivacyFactoryCalls);

    [Fact]
    public void ConcurrentFirstAccessToPerformanceYieldsOneInstance() => AssertSingle(r => r.Performance, r => r.PerformanceFactoryCalls);

    private static void AssertSame<T>(Func<FacadeRuntime, T> get) where T : class => AssertSingle(get, _ => 1);

    [Fact]
    public void ConcurrentFirstAccessToFeedbackYieldsOneInstance() => AssertSame(r => r.Feedback);

    [Fact]
    public void ConcurrentFirstAccessToViewHierarchyHubYieldsOneInstance() => AssertSame(r => r.ViewHierarchyHub);

    [Fact]
    public void ConcurrentFirstAccessToExceptionServiceYieldsOneInstance() => AssertSame(r => r.ExceptionService);

    [Fact]
    public void ConcurrentFirstAccessToExceptionHandlersYieldsOneInstance() => AssertSame(r => r.ExceptionHandlers);

    [Fact]
    public void ConcurrentFirstAccessToReportServiceYieldsOneInstance() => AssertSame(r => r.ReportService);

    [Fact]
    public void ConcurrentFirstAccessToAppearanceYieldsOneInstance() => AssertSame(r => r.Appearance);

    [Fact]
    public async Task ManualRegionsBindToThePrivacyTheRuntimeReturns()
    {
        for (var i = 0; i < Rounds; i++)
        {
            var rt = new FacadeRuntime(new FakeNativeCore(null));
            using var barrier = new Barrier(2);
            var a = Task.Factory.StartNew(() => { barrier.SignalAndWait(); return (object)rt.Privacy; }, TaskCreationOptions.LongRunning);
            var b = Task.Factory.StartNew(() => { barrier.SignalAndWait(); return (object)rt.ManualRegions; }, TaskCreationOptions.LongRunning);
            var priv = await a;
            await b;
            Assert.Same(priv, rt.Privacy);
        }
    }
}
