using System;
using System.Collections.Generic;
using System.Reflection;

namespace BugseePlugin.Extensions.Logging.Tests;

/// <summary>
/// An IBugsee that records AddLogEntry and answers everything else with a default, so the test does not have to change
/// whenever another module adds a member to the interface.
/// </summary>
public class RecordingBugsee : DispatchProxy
{
    public List<(string? Tag, string? Message, BugseeLogLevel Level)> Entries { get; } = new();

    public bool Throw { get; set; }

    public static (IBugsee Proxy, RecordingBugsee Recorder) Create()
    {
        var proxy = Create<IBugsee, RecordingBugsee>();
        return (proxy, (RecordingBugsee)(object)proxy);
    }

    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
    {
        if (targetMethod?.Name == nameof(IBugsee.AddLogEntry) && args != null)
        {
            if (Throw)
            {
                throw new InvalidOperationException("sink exploded");
            }
            lock (Entries)
            {
                Entries.Add(((string?)args[0], (string?)args[1], (BugseeLogLevel)args[2]!));
            }
            return true;
        }
        var type = targetMethod?.ReturnType;
        return type != null && type != typeof(void) && type.IsValueType ? Activator.CreateInstance(type) : null;
    }
}
