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

    private static T[] Race<T>(Func<FacadeRuntime, T> get)
    {
        var rt = new FacadeRuntime(new FakeNativeCore(null));
        using var barrier = new Barrier(Threads);
        var tasks = Enumerable.Range(0, Threads)
            .Select(_ => Task.Factory.StartNew(() => { barrier.SignalAndWait(); return get(rt); }, TaskCreationOptions.LongRunning))
            .ToArray();
        return tasks.Select(t => t.Result).ToArray();
    }

    private static void AssertSingle<T>(Func<FacadeRuntime, T> get) where T : class
    {
        for (var i = 0; i < Rounds; i++)
        {
            var got = Race(get);
            Assert.All(got, g => Assert.Same(got[0], g));
        }
    }

    [Fact]
    public void ConcurrentFirstAccessToDataYieldsOneInstance() => AssertSingle(r => r.Data);

    [Fact]
    public void ConcurrentFirstAccessToPrivacyYieldsOneInstance() => AssertSingle(r => r.Privacy);

    [Fact]
    public void ConcurrentFirstAccessToPerformanceYieldsOneInstance() => AssertSingle(r => r.Performance);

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
