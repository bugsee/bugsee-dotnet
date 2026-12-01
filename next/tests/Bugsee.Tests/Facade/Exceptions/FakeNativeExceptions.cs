using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Facade.Exceptions;
using BugseePlugin.Internal.Reports;
using BugseePlugin.Internal.Safety;

namespace BugseePlugin.Tests.Facade.Exceptions;

internal sealed record NativeExceptionCall(ManagedExceptionPayload Payload, string? Domain, int SkipFrames, bool Unhandled, bool Terminating);

/// <summary>Recording fake of <see cref="INativeExceptions"/> (the model fake shape of docs/facade/design-rules.md, "Seams").</summary>
internal sealed class FakeNativeExceptions : INativeExceptions
{
    public bool Running { get; set; } = true;

    public bool ThrowOnCall { get; set; }

    public bool ThrowOnRead { get; set; }

    /// <summary>What the native completion answers; null means it never completes by itself (see <see cref="Pending"/>).</summary>
    public bool? Answer { get; set; } = true;

    public List<NativeExceptionCall> Calls { get; } = new();

    public List<Action<bool>> Pending { get; } = new();

    public FakeExceptionHooks FakeHooks { get; } = new();

    public FakeTerminator FakeTerminator { get; } = new();

    public bool IsRunning
    {
        get
        {
            if (ThrowOnRead)
            {
                throw new InvalidOperationException("native says SECRET-VALUE-123");
            }
            return Running;
        }
    }

    public IExceptionHookSource Hooks => FakeHooks;

    public IProcessTerminator Terminator => FakeTerminator;

    public void LogException(ManagedExceptionPayload payload, string domain, int skipFrames, Action<bool> completion) =>
        Record(new NativeExceptionCall(payload, domain, skipFrames, false, false), completion);

    public void LogUnhandledException(ManagedExceptionPayload payload, bool processIsTerminating, Action<bool> completion) =>
        Record(new NativeExceptionCall(payload, null, 0, true, processIsTerminating), completion);

    private void Record(NativeExceptionCall call, Action<bool> completion)
    {
        Calls.Add(call);
        FakeTerminator.Order.Add("record");
        if (ThrowOnCall)
        {
            throw new InvalidOperationException("native says SECRET-VALUE-123");
        }
        if (Answer.HasValue)
        {
            completion(Answer.Value);
        }
        else
        {
            Pending.Add(completion);
        }
    }

    public FacadeRuntime Runtime(IDeadlineScheduler? scheduler = null) =>
        new FacadeRuntime(new Core.FakeNativeCore(NativePlatform.Android)).UseExceptions(this, scheduler);
}

internal sealed class FakeExceptionHooks : IExceptionHookSource
{
    public IExceptionHookSink? Sink { get; private set; }

    public BugseeExceptionHandlers Attached { get; private set; }

    public int Attaches { get; private set; }

    public int Detaches { get; private set; }

    public bool ThrowOnAttach { get; set; }

    public void Attach(IExceptionHookSink sink, BugseeExceptionHandlers which)
    {
        if (ThrowOnAttach)
        {
            throw new InvalidOperationException("native says SECRET-VALUE-123");
        }
        Attaches++;
        Sink = sink;
        Attached = which;
    }

    public void Detach()
    {
        Detaches++;
        Attached = BugseeExceptionHandlers.None;
    }
}

internal sealed class FakeTerminator : IProcessTerminator
{
    public int Aborts { get; private set; }

    public bool Throw { get; set; }

    public List<string> Order { get; } = new();

    public void Abort()
    {
        Aborts++;
        Order.Add("abort");
        if (Throw)
        {
            throw new InvalidOperationException("abort failed");
        }
    }
}

/// <summary>A scheduler the test advances by hand.</summary>
internal sealed class FacadeManualScheduler : IDeadlineScheduler
{
    private readonly List<(TimeSpan Delay, Action Callback, bool[] Cancelled)> _scheduled = new();

    public int Scheduled => _scheduled.Count;

    public IDisposable Schedule(TimeSpan delay, Action callback)
    {
        var cancelled = new bool[1];
        _scheduled.Add((delay, callback, cancelled));
        return new Cancel(cancelled);
    }

    public TimeSpan? LastDelay => _scheduled.Count == 0 ? null : _scheduled[^1].Delay;

    /// <summary>Fires every callback that was not cancelled.</summary>
    public void FireAll()
    {
        foreach (var (_, callback, cancelled) in _scheduled.ToArray())
        {
            if (!cancelled[0])
            {
                callback();
            }
        }
    }

    private sealed class Cancel : IDisposable
    {
        private readonly bool[] _cancelled;

        public Cancel(bool[] cancelled) => _cancelled = cancelled;

        public void Dispose() => _cancelled[0] = true;
    }
}
