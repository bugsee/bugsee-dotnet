using System.Collections.Generic;

namespace BugseePlugin.Internal.Facade.Data
{
    /// <summary>
    /// Plain net8.0 (no native SDK), design rule 9: the user identifier and the attributes live in memory so app code
    /// and tests read back what they set; events, traces, logs, breadcrumbs and notifications are dropped.
    /// One instance per <c>FacadeRuntime</c>, so tests that override the runtime do not share state.
    /// </summary>
    internal sealed class NeutralData : INativeData
    {
        public bool AttributesWidenFloats => false;

        public void SetUserIdentifier(string? identifier)
        {
        }

        public string? GetUserIdentifier() => null;

        public void ClearUserIdentifier()
        {
        }

        public bool SetAttribute(string name, object value) => false;

        public object? GetAttribute(string name) => null;

        public IReadOnlyDictionary<string, object> GetAllAttributes() => new Dictionary<string, object>();

        public bool ClearAttribute(string name) => false;

        public bool ClearAllAttributes() => false;

        public bool Event(string name, IReadOnlyDictionary<string, object?>? parameters) => false;

        public bool Trace(string name, object value) => false;

        public void Log(string message, BugseeLogLevel level)
        {
        }

        public bool AddBreadcrumb(string category, string message, string level, IReadOnlyDictionary<string, object?>? data) => false;

        public bool Notify(string title, string? body, BugseeSeverityLevel? severity, IReadOnlyDictionary<string, string>? fields, bool urgent) => false;
    }
}
