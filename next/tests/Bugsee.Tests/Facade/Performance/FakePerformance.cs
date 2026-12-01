using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Facade.Performance;

namespace BugseePlugin.Tests.Facade.Performance;

/// <summary>Recording fake of the spans seam. Handles are <see cref="FakeHandle"/> objects with an id.</summary>
internal sealed class FakePerformance : INativePerformance
{
    public const string Secret = "NATIVE-SECRET-VALUE-123";

    private int _next;

    public sealed class FakeHandle
    {
        public FakeHandle(int id) => Id = id;

        public int Id { get; }
    }

    public List<string> Calls { get; } = new();

    public long SessionId { get; set; } = 1;

    public bool Throws { get; set; }

    /// <summary>Reading <see cref="Session"/> throws.</summary>
    public bool ThrowOnSession { get; set; }

    /// <summary>Starts return no handle (the SDK declined).</summary>
    public bool ReturnNull { get; set; }

    public IReadOnlyDictionary<string, object>? LastTransactionAttributes { get; private set; }

    public long Session => ThrowOnSession ? throw new InvalidOperationException(Secret) : SessionId;

    private void Enter()
    {
        if (Throws)
        {
            throw new InvalidOperationException(Secret);
        }
    }

    private object? _lastHandle;

    /// <summary>Hands the most recently created handle to the test and forgets it, so the fake never keeps a handle alive.</summary>
    public object? TakeLastHandle()
    {
        var handle = _lastHandle;
        _lastHandle = null;
        return handle;
    }

    private object? NewHandle() => _lastHandle = ReturnNull ? null : new FakeHandle(++_next);

    private static int Id(object? h) => h is FakeHandle f ? f.Id : -1;

    public object? StartTransaction(string name, string operation, IReadOnlyDictionary<string, object>? attributes)
    {
        Calls.Add($"StartTransaction({name},{operation})");
        Enter();
        LastTransactionAttributes = attributes;
        return NewHandle();
    }

    public object? StartSpan(string operation, string? description)
    {
        Calls.Add($"StartSpan({operation},{description})");
        Enter();
        return NewHandle();
    }

    public object? StartChild(object parent, string operation, string? description)
    {
        Calls.Add($"StartChild({Id(parent)},{operation},{description})");
        Enter();
        return NewHandle();
    }

    public void SetName(object span, string name)
    {
        Calls.Add($"SetName({Id(span)},{name})");
        Enter();
    }

    public void SetDescription(object span, string? description)
    {
        Calls.Add($"SetDescription({Id(span)},{description})");
        Enter();
    }

    public void SetAttribute(object span, string key, object value)
    {
        Calls.Add($"SetAttribute({Id(span)},{key},{value})");
        Enter();
    }

    public void SetStatus(object span, BugseeSpanStatus status)
    {
        Calls.Add($"SetStatus({Id(span)},{status})");
        Enter();
    }

    public void Finish(object span, BugseeSpanStatus? status)
    {
        Calls.Add($"Finish({Id(span)},{(status.HasValue ? status.Value.ToString() : "-")})");
        Enter();
    }
}
