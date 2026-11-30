using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Facade.Data;
using BugseePlugin.Internal.Safety;
using Native = global::Com.Bugsee.Library;

namespace BugseePlugin.Platforms.Droid.Facade
{
    /// <summary>
    /// Android implementation of <see cref="INativeData"/>: forwards the already validated arguments to the SDK's public
    /// static API. Conversions only; what crosses is decided by <see cref="NativeDataMarshal"/>. Event, Trace, Log, AddBreadcrumb
    /// and Notify return void natively, so they answer true after a call that did not throw. Not verified on a device.
    /// </summary>
    internal sealed class AndroidNativeData : INativeData
    {
        public bool AttributesWidenFloats => true;

        public void SetUserIdentifier(string? identifier) => Native.Bugsee.UserIdentifier = identifier;

        public string? GetUserIdentifier() => Native.Bugsee.UserIdentifier;

        public void ClearUserIdentifier() => Native.Bugsee.ClearUserIdentifier();

        public bool SetAttribute(string name, object value)
        {
            if (!(AndroidJavaValues.ToJava(value) is Java.IO.ISerializable stored))
            {
                return false;
            }
            Native.Bugsee.SetAttribute(name, stored);
            return true;
        }

        public object? GetAttribute(string name) => AndroidJavaValues.FromJava(Native.Bugsee.GetAttribute(name));

        public IReadOnlyDictionary<string, object> GetAllAttributes()
        {
            var result = new Dictionary<string, object>(StringComparer.Ordinal);
            var all = Native.Bugsee.AllAttributes;
            if (all == null) return result;
            foreach (var pair in all)
            {
                var value = AndroidJavaValues.FromJava(pair.Value);
                if (value != null) result[pair.Key] = value;
            }
            return result;
        }

        public bool ClearAttribute(string name)
        {
            Native.Bugsee.ClearAttribute(name);
            return true;
        }

        public bool ClearAllAttributes()
        {
            Native.Bugsee.ClearAllAttributes();
            return true;
        }

        public bool Event(string name, IReadOnlyDictionary<string, object?>? parameters)
        {
            if (parameters == null)
            {
                Native.Bugsee.Event(name);
            }
            else
            {
                Native.Bugsee.Event(name, AndroidJavaValues.ToJavaDictionary(parameters)!);
            }
            return true;
        }

        public bool Trace(string name, object value)
        {
            Native.Bugsee.Trace(name, AndroidJavaValues.ToJava(value));
            return true;
        }

        public void Log(string message, BugseeLogLevel level)
        {
            var name = NativeDataMarshal.AndroidLogLevelName(level) ?? throw new InvalidOperationException(SafeError.Describe("Android log level"));
            Native.Bugsee.Log(message, Native.Contracts.Options.LogLevel.ValueOf(name));
        }

        public bool AddBreadcrumb(string category, string message, string level, IReadOnlyDictionary<string, object?>? data)
        {
            var levelName = NativeDataMarshal.AndroidBreadcrumbLevel(level) ?? throw new InvalidOperationException(SafeError.Describe("Android breadcrumb level"));
            var factory = Native.Bugsee.ExchangeFactory;
            var crumb = factory.CreateBreadcrumb(
                factory.CurrentTimestamp(),
                category,
                message,
                Native.Contracts.Exchange.IBreadcrumb.Level.ValueOf(levelName),
                NativeDataMarshal.CustomerBreadcrumbType,
                AndroidJavaValues.ToJavaDictionary(data)!)
                ?? throw new InvalidOperationException(SafeError.Describe("Android breadcrumb factory"));
            Native.Bugsee.AddBreadcrumb(crumb);
            return true;
        }

        public bool Notify(string title, string? body, BugseeSeverityLevel? severity, IReadOnlyDictionary<string, string>? fields, bool urgent)
        {
            var call = NativeDataMarshal.PlanNotify(title, body, severity, fields, urgent);
            if (call.Shape == NotifyShape.Title)
            {
                Native.Bugsee.Notify(call.Title);
                return true;
            }
            if (call.Shape == NotifyShape.Body)
            {
                Native.Bugsee.Notify(call.Title, call.Body);
                return true;
            }

            var severityName = NativeDataMarshal.AndroidSeverityName(call.Severity) ?? throw new InvalidOperationException(SafeError.Describe("Android severity"));
            var native = Native.Contracts.Options.IssueSeverity.ValueOf(severityName);
            if (call.Shape == NotifyShape.Severity)
            {
                Native.Bugsee.Notify(call.Title, call.Body, native);
                return true;
            }

            var copy = call.Fields == null ? null : new Dictionary<string, string>(call.Fields.Count, StringComparer.Ordinal);
            if (copy != null)
            {
                foreach (var pair in call.Fields!) copy[pair.Key] = pair.Value;
            }
            if (call.Shape == NotifyShape.Fields)
            {
                Native.Bugsee.Notify(call.Title, call.Body, native, copy);
            }
            else
            {
                Native.Bugsee.Notify(call.Title, call.Body, native, copy, call.Urgent);
            }
            return true;
        }
    }
}
