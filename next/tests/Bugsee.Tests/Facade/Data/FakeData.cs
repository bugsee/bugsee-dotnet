using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Facade.Data;

namespace BugseePlugin.Tests.Facade.Data;

/// <summary>
/// Recording fake of the data seam. It stores attributes like a native SDK (a float is widened to a double when
/// <see cref="WidenFloats"/> says so), records every call, and can throw, drop silently or say no.
/// </summary>
internal sealed class FakeData : INativeData
{
    public const string Secret = "NATIVE-SECRET-VALUE-123";

    public List<string> Calls { get; } = new();

    public Dictionary<string, object> Attributes { get; } = new(StringComparer.Ordinal);

    public string? UserIdentifier { get; set; }

    public bool Throws { get; set; }

    /// <summary>SetAttribute answers true but keeps nothing (the SDK dropped the value).</summary>
    public bool DropAttributes { get; set; }

    /// <summary>Every bool-returning call answers this.</summary>
    public bool Answer { get; set; } = true;

    /// <summary>Behavior: the store keeps floats and doubles at float precision, like the Android attribute store.</summary>
    public bool WidenFloats { get; set; }

    /// <summary>What the seam declares to the facade; null means "whatever the behavior is".</summary>
    public bool? DeclareWidening { get; set; }

    public bool AttributesWidenFloats => DeclareWidening ?? WidenFloats;

    public (string Name, IReadOnlyDictionary<string, object?>? Parameters)? LastEvent { get; private set; }

    public (string Name, object Value)? LastTrace { get; private set; }

    public (string Message, BugseeLogLevel Level)? LastLog { get; private set; }

    public (string Category, string Message, string Level, IReadOnlyDictionary<string, object?>? Data)? LastBreadcrumb { get; private set; }

    public (string Title, string? Body, BugseeSeverityLevel? Severity, IReadOnlyDictionary<string, string>? Fields, bool Urgent)? LastNotify { get; private set; }

    private void Enter(string call)
    {
        Calls.Add(call);
        if (Throws)
        {
            throw new InvalidOperationException(Secret);
        }
    }

    public void SetUserIdentifier(string? identifier)
    {
        Enter(nameof(SetUserIdentifier));
        UserIdentifier = identifier;
    }

    public string? GetUserIdentifier()
    {
        Enter(nameof(GetUserIdentifier));
        return UserIdentifier;
    }

    public void ClearUserIdentifier()
    {
        Enter(nameof(ClearUserIdentifier));
        UserIdentifier = null;
    }

    public bool SetAttribute(string name, object value)
    {
        Enter(nameof(SetAttribute));
        if (!Answer)
        {
            return false;
        }
        if (!DropAttributes)
        {
            Attributes[name] = WidenFloats ? Widen(value) : value;
        }
        return true;
    }

    private static object Widen(object value) => value switch
    {
        float f => (double)f,
        double d => (double)(float)d,
        _ => value,
    };

    public object? GetAttribute(string name)
    {
        Enter(nameof(GetAttribute));
        return Attributes.TryGetValue(name, out var v) ? v : null;
    }

    public IReadOnlyDictionary<string, object> GetAllAttributes()
    {
        Enter(nameof(GetAllAttributes));
        return Attributes; // the live store, as a native binding may hand out: the facade must copy it
    }

    public bool ClearAttribute(string name)
    {
        Enter(nameof(ClearAttribute));
        Attributes.Remove(name);
        return Answer;
    }

    public bool ClearAllAttributes()
    {
        Enter(nameof(ClearAllAttributes));
        Attributes.Clear();
        return Answer;
    }

    public bool Event(string name, IReadOnlyDictionary<string, object?>? parameters)
    {
        Enter(nameof(Event));
        LastEvent = (name, parameters);
        return Answer;
    }

    public bool Trace(string name, object value)
    {
        Enter(nameof(Trace));
        LastTrace = (name, value);
        return Answer;
    }

    public void Log(string message, BugseeLogLevel level)
    {
        Enter(nameof(Log));
        LastLog = (message, level);
    }

    public bool AddBreadcrumb(string category, string message, string level, IReadOnlyDictionary<string, object?>? data)
    {
        Enter(nameof(AddBreadcrumb));
        LastBreadcrumb = (category, message, level, data);
        return Answer;
    }

    public bool Notify(string title, string? body, BugseeSeverityLevel? severity, IReadOnlyDictionary<string, string>? fields, bool urgent)
    {
        Enter(nameof(Notify));
        LastNotify = (title, body, severity, fields, urgent);
        return Answer;
    }
}
