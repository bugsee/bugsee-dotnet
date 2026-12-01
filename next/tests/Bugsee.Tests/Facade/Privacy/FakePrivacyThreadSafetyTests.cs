using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading;
using Xunit;

namespace BugseePlugin.Tests.Facade.Privacy;

/// <summary>
/// The recording fake is called from many threads by the concurrency tests; its own counters must not lose updates, or a
/// correct product (ManualSecureRegions holds a lock around its state) is blamed for the fake's race.
/// </summary>
public class FakePrivacyThreadSafetyTests
{
    [Fact]
    public void ConcurrentPublishesAreAllCountedAndRecorded()
    {
        const int threads = 8;
        const int perThread = 20000;
        var fake = new FakePrivacy();
        using var barrier = new Barrier(threads);
        var faults = new ConcurrentBag<Exception>();
        var workers = Enumerable.Range(0, threads).Select(_ => new Thread(() =>
        {
            barrier.SignalAndWait();
            try
            {
                for (var i = 0; i < perThread; i++)
                {
                    fake.PublishSecureRectangles();
                }
            }
            catch (Exception ex)
            {
                faults.Add(ex);
            }
        })).ToArray();
        foreach (var w in workers) w.Start();
        foreach (var w in workers) w.Join();

        Assert.Empty(faults);
        Assert.Equal(threads * perThread, fake.Publishes);
        Assert.Equal(threads * perThread, fake.Calls.Count);
    }
}
