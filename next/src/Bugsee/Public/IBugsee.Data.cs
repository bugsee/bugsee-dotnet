using System;
using System.Collections.Generic;

namespace BugseePlugin
{
    public partial interface IBugsee
    {
        /// <summary>See <see cref="Bugsee.SetUserIdentifier"/>.</summary>
        void SetUserIdentifier(string? id);

        /// <summary>See <see cref="Bugsee.GetUserIdentifier"/>.</summary>
        string? GetUserIdentifier();

        /// <summary>See <see cref="Bugsee.ClearUserIdentifier"/>.</summary>
        void ClearUserIdentifier();

        /// <summary>The user identifier under its old name. See <see cref="Bugsee.Email"/>.</summary>
        [Obsolete("Use SetUserIdentifier and GetUserIdentifier.", false)]
        string? Email { get; set; }

        /// <summary>See <see cref="Bugsee.SetAttribute"/>.</summary>
        bool SetAttribute(string name, object value);

        /// <summary>See <see cref="Bugsee.ClearAttribute"/>.</summary>
        bool ClearAttribute(string name);

        /// <summary>See <see cref="Bugsee.GetAttribute(string)"/>.</summary>
        object? GetAttribute(string name);

        /// <summary>See <see cref="Bugsee.GetAttribute{T}(string, out T)"/>.</summary>
        bool GetAttribute<T>(string name, out T? result);

        /// <summary>See <see cref="Bugsee.ClearAllAttributes"/>.</summary>
        bool ClearAllAttributes();

        /// <summary>See <see cref="Bugsee.GetAllAttributes"/>.</summary>
        IReadOnlyDictionary<string, object> GetAllAttributes();

        /// <summary>See <see cref="Bugsee.Event"/>.</summary>
        bool Event(string name, IDictionary<string, object?>? parameters = null);

        /// <summary>See <see cref="Bugsee.Trace"/>.</summary>
        void Trace(string name, object value);

        /// <summary>See <see cref="Bugsee.Log"/>.</summary>
        void Log(string message, BugseeLogLevel level = BugseeLogLevel.Debug);

        /// <summary>See <see cref="Bugsee.AddBreadcrumb"/>.</summary>
        bool AddBreadcrumb(BugseeBreadcrumb crumb);

        /// <summary>See <see cref="Bugsee.Notify"/>.</summary>
        bool Notify(string title, string? body = null, BugseeSeverityLevel? severity = null, IReadOnlyDictionary<string, string>? fields = null, bool urgent = false);
    }
}

namespace BugseePlugin.Internal.Facade.Core
{
    internal sealed partial class BugseeInstance
    {
        public void SetUserIdentifier(string? id) => Bugsee.SetUserIdentifier(id);

        public string? GetUserIdentifier() => Bugsee.GetUserIdentifier();

        public void ClearUserIdentifier() => Bugsee.ClearUserIdentifier();

#pragma warning disable CS0618
        public string? Email
        {
            get => Bugsee.Email;
            set => Bugsee.Email = value;
        }
#pragma warning restore CS0618

        public bool SetAttribute(string name, object value) => Bugsee.SetAttribute(name, value);

        public bool ClearAttribute(string name) => Bugsee.ClearAttribute(name);

        public object? GetAttribute(string name) => Bugsee.GetAttribute(name);

        public bool GetAttribute<T>(string name, out T? result) => Bugsee.GetAttribute<T>(name, out result);

        public bool ClearAllAttributes() => Bugsee.ClearAllAttributes();

        public IReadOnlyDictionary<string, object> GetAllAttributes() => Bugsee.GetAllAttributes();

        public bool Event(string name, IDictionary<string, object?>? parameters = null) => Bugsee.Event(name, parameters);

        public void Trace(string name, object value) => Bugsee.Trace(name, value);

        public void Log(string message, BugseeLogLevel level = BugseeLogLevel.Debug) => Bugsee.Log(message, level);

        public bool AddBreadcrumb(BugseeBreadcrumb crumb) => Bugsee.AddBreadcrumb(crumb);

        public bool Notify(string title, string? body = null, BugseeSeverityLevel? severity = null, IReadOnlyDictionary<string, string>? fields = null, bool urgent = false) =>
            Bugsee.Notify(title, body, severity, fields, urgent);
    }
}
