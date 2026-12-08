using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BugseePlugin.Internal.Channel;

namespace BugseePlugin.Tests.Channel;

/// <summary>Controllable clock and scheduler: time moves only when a test says so.</summary>
internal sealed class ManualTime : IClock, IScheduler
{
    private sealed class Item : IDisposable
    {
        public long Due;
        public Action? Callback;
        public void Dispose() => Callback = null;
    }

    private readonly List<Item> _items = new();
    private readonly object _gate = new();
    private long _now;

    public long NowMs { get { lock (_gate) return _now; } }

    public int ScheduledCount
    {
        get { lock (_gate) return _items.FindAll(i => i.Callback != null).Count; }
    }

    public IDisposable Schedule(TimeSpan delay, Action callback)
    {
        var item = new Item { Due = NowMs + (long)delay.TotalMilliseconds, Callback = callback };
        lock (_gate) _items.Add(item);
        return item;
    }

    public void Advance(TimeSpan by)
    {
        long target;
        lock (_gate) target = _now + (long)by.TotalMilliseconds;
        while (true)
        {
            Item? next = null;
            lock (_gate)
            {
                foreach (var i in _items)
                {
                    if (i.Callback != null && i.Due <= target && (next == null || i.Due < next.Due)) next = i;
                }
                if (next == null) { _now = target; return; }
                _now = Math.Max(_now, next.Due);
            }
            var cb = next.Callback;
            next.Callback = null;
            cb?.Invoke();
        }
    }
}

/// <summary>A channel that records what crossed it.</summary>
internal sealed class FakeChannel : IWrapperChannel
{
    public FakeChannel(ChannelPlatformFacts? platform = null, ChannelCapabilities capabilities = ChannelCapabilities.Modern)
    {
        Platform = platform ?? ChannelPlatformFacts.Android;
        Capabilities = capabilities;
    }

    public ChannelPlatformFacts Platform { get; }
    public ChannelCapabilities Capabilities { get; set; }
    public Func<long> Clock { get; set; } = () => 1000;
    public Action<string>? OnCall { get; set; }
    public bool ThrowOnLog { get; set; }

    public readonly List<string> Calls = new();
    public readonly List<LogEvent> Logs4 = new();
    public readonly List<LogEvent> Logs5 = new();
    public readonly List<(NetworkEventRecord Event, bool RequiresFiltering)> Network = new();
    public readonly List<(BreadcrumbRecord Crumb, bool RequiresFiltering)> Crumbs = new();
    public int ReadyCalls;

    public void Log(string? tag, string? message, LogLevel? level, LogSource source)
    {
        OnCall?.Invoke("log4");
        if (ThrowOnLog) throw new InvalidOperationException("native secret text");
        lock (Calls) { Calls.Add("log4:" + message); Logs4.Add(new LogEvent(tag, message, level, source, -2)); }
    }

    public void Log(string? tag, string? message, LogLevel? level, LogSource source, long timestampMillis)
    {
        OnCall?.Invoke("log5");
        if (ThrowOnLog) throw new InvalidOperationException("native secret text");
        lock (Calls) { Calls.Add("log5:" + message); Logs5.Add(new LogEvent(tag, message, level, source, timestampMillis)); }
    }

    public void AddNetworkEvent(NetworkEventRecord networkEvent, bool requiresFiltering)
    {
        lock (Calls) { Calls.Add("net:" + networkEvent.Id); Network.Add((networkEvent, requiresFiltering)); }
    }

    public void AddBreadcrumb(BreadcrumbRecord breadcrumb, bool requiresFiltering)
    {
        lock (Calls) { Calls.Add("crumb:" + breadcrumb.Message); Crumbs.Add((breadcrumb, requiresFiltering)); }
    }

    public long CurrentTimeMillis() => Clock();

    public void OnWrapperReady() => ReadyCalls++;
}

internal static class T
{
    public static NetworkEventRecord Net(string id)
        => new NetworkEventRecord(id, "GET", "https://example.invalid/x", null, 0, null, null, null, 0);

    public static BreadcrumbRecord Crumb(string message, string? level = "info", long ts = 0)
        => new BreadcrumbRecord("cat", "manual", message, level, null, ts);
}

/// <summary>
/// Runs a body on its own dedicated thread. Unlike <c>Task.Run</c> it never waits for a thread-pool worker, so a pool
/// kept busy by other tests (or other test assemblies on a small CI runner) cannot delay it. Concurrency tests use it
/// for every "another thread does X" step so that their outcome depends only on the handshakes they set up.
/// </summary>
internal static class OffThread
{
    public static Task Run(Action body)
    {
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new System.Threading.Thread(() =>
        {
            try { body(); done.SetResult(); }
            catch (Exception e) { done.SetException(e); }
        }) { IsBackground = true, Name = "OffThread test step" };
        thread.Start();
        return done.Task;
    }
}

internal static class Blocking
{
    /// <summary>
    /// Deadlock detector, not a time budget: a step that cannot finish (a lock held across a native call) would
    /// otherwise hang the run forever. The passing path never comes close; nothing asserts how FAST a step is.
    /// </summary>
    public static readonly TimeSpan DeadlockGuard = TimeSpan.FromSeconds(60);

#pragma warning disable xUnit1031
    /// <summary>Waits for a step to finish and rethrows its failure; fails only if it deadlocked.</summary>
    public static void Completes(Task task, string because = "the step deadlocked")
    {
        if (!((IAsyncResult)task).AsyncWaitHandle.WaitOne(DeadlockGuard)) throw new Xunit.Sdk.XunitException(because);
        task.GetAwaiter().GetResult(); // rethrows the step's own assertion failure unwrapped
    }

    /// <summary>Waits for a handshake signal; fails only if it never comes.</summary>
    public static void Signalled(System.Threading.ManualResetEventSlim signal, string because = "the handshake never arrived")
    {
        if (!signal.Wait(DeadlockGuard)) throw new Xunit.Sdk.XunitException(because);
    }
#pragma warning restore xUnit1031
}

/// <summary>Runs drain work immediately on the calling thread: for tests that are about WHAT is sent, not WHERE.</summary>
internal sealed class InlineScheduler : IBacklogScheduler
{
    public void Post(Action work) => work();
}

/// <summary>Queues drain work; a test decides when (and on which thread) it runs. Deterministic.</summary>
internal sealed class ManualScheduler : IBacklogScheduler
{
    private readonly Queue<Action> _queue = new();
    public int Pending { get { lock (_queue) return _queue.Count; } }
    public int Posted;

    public void Post(Action work)
    {
        lock (_queue) { _queue.Enqueue(work); Posted++; }
    }

    /// <summary>Runs exactly one queued job on the calling thread; false if none.</summary>
    public bool RunOne()
    {
        Action? a;
        lock (_queue) { if (_queue.Count == 0) return false; a = _queue.Dequeue(); }
        a();
        return true;
    }

    public void RunAll() { while (RunOne()) { } }
}
