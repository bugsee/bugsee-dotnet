using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;

namespace BugseePlugin.Internal.Facade.Data
{
    /// <summary>
    /// Plain net8.0 (no native SDK), design rule 9: the user identifier and the attributes live in memory so app code
    /// and tests read back what they set; events, traces, logs, breadcrumbs and notifications are dropped.
    /// One instance per <c>FacadeRuntime</c>, so tests that override the runtime do not share state.
    /// </summary>
    internal sealed class NeutralData : INativeData
    {
        private readonly ConcurrentDictionary<string, object> _attributes = new ConcurrentDictionary<string, object>(StringComparer.Ordinal);
        private string? _user;

        public bool AttributesWidenFloats => false;

        public void SetUserIdentifier(string? identifier) => Volatile.Write(ref _user, identifier);

        public string? GetUserIdentifier() => Volatile.Read(ref _user);

        public void ClearUserIdentifier() => Volatile.Write(ref _user, null);

        public bool SetAttribute(string name, object value)
        {
            _attributes[name] = value;
            return true;
        }

        public object? GetAttribute(string name) => _attributes.TryGetValue(name, out var value) ? value : null;

        public IReadOnlyDictionary<string, object> GetAllAttributes() => new Dictionary<string, object>(_attributes, StringComparer.Ordinal);

        public bool ClearAttribute(string name)
        {
            _attributes.TryRemove(name, out _);
            return true;
        }

        public bool ClearAllAttributes()
        {
            _attributes.Clear();
            return true;
        }

        public bool Event(string name, IReadOnlyDictionary<string, object?>? parameters) => false;

        public bool Trace(string name, object value) => false;

        public void Log(string message, BugseeLogLevel level)
        {
        }

        public bool AddBreadcrumb(string category, string message, string level, IReadOnlyDictionary<string, object?>? data) => false;

        public bool Notify(string title, string? body, BugseeSeverityLevel? severity, IReadOnlyDictionary<string, string>? fields, bool urgent) => false;
    }
}
