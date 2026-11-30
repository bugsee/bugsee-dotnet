using System.Collections.Generic;

namespace BugseePlugin.Internal.Facade.Data
{
    /// <summary>
    /// PHASE (b) SEAM. What the data area (user identifier, attributes, events, traces, app log, breadcrumbs, notify)
    /// needs from the native SDK, in managed types. The managed core (argument validation, normalisation, read-back,
    /// payload copying) lives in <see cref="DataOperations"/> and only ever calls this interface. The Android and iOS
    /// implementations (Platforms/*/Facade/Data, written once the bindings expose the members listed in
    /// docs/facade/p3-data.md) are conversions only. Plain net8.0 uses <see cref="NeutralData"/>.
    /// The native Event, Trace, Log, AddBreadcrumb and Notify calls return void on both SDKs, so the bool results of those
    /// methods carry no native answer: implementations return true after a non-throwing call (native returns void).
    /// Every method may throw; the facade's guard catches it. Nothing here may be called with a value that was not
    /// validated by <see cref="DataOperations"/> first.
    /// </summary>
    internal interface INativeData
    {
        /// <summary>True where the native attribute store widens a stored float to double (Android), so the read-back must allow it.</summary>
        bool AttributesWidenFloats { get; }

        void SetUserIdentifier(string? identifier);

        string? GetUserIdentifier();

        void ClearUserIdentifier();

        /// <summary>True when the SDK accepted the call (it may still have dropped the value; the facade reads it back).</summary>
        bool SetAttribute(string name, object value);

        object? GetAttribute(string name);

        IReadOnlyDictionary<string, object> GetAllAttributes();

        bool ClearAttribute(string name);

        bool ClearAllAttributes();

        /// <summary>The payload is a validated, deep-copied tree of dictionaries, lists, strings, booleans and numbers (null leaves allowed).</summary>
        bool Event(string name, IReadOnlyDictionary<string, object?>? parameters);

        bool Trace(string name, object value);

        void Log(string message, BugseeLogLevel level);

        /// <summary>The level crosses by NAME ("debug", "info", "warning", "error", "fatal"), never by number (design rule 7).</summary>
        bool AddBreadcrumb(string category, string message, string level, IReadOnlyDictionary<string, object?>? data);

        bool Notify(string title, string? body, BugseeSeverityLevel? severity, IReadOnlyDictionary<string, string>? fields, bool urgent);
    }
}
