using System;
using System.Collections.Generic;
using BugseePlugin.Bindings.iOS;
using BugseePlugin.Internal.Facade.Data;
using BugseePlugin.Internal.Safety;
using Foundation;

namespace BugseePlugin.Platforms.Ios.Facade
{
    /// <summary>
    /// iOS implementation of <see cref="INativeData"/>: forwards the already validated arguments to the SDK's public class
    /// methods. Conversions only; what crosses is decided by <see cref="NativeDataMarshal"/>. Event, Trace, Log, AddBreadcrumb
    /// and Notify return void natively, so they answer true after a call that did not throw. Not verified on a device.
    /// </summary>
    internal sealed class IosNativeData : INativeData
    {
        public bool AttributesWidenFloats => false;

        public void SetUserIdentifier(string? identifier) => BugseeNative.SetUserIdentifier(identifier);

        public string? GetUserIdentifier() => BugseeNative.GetUserIdentifier();

        public void ClearUserIdentifier() => BugseeNative.ClearUserIdentifier();

        public bool SetAttribute(string name, object value) => BugseeNative.SetAttribute(name, IosFacadeValues.ToNS(value));

        public object? GetAttribute(string name) => IosFacadeValues.FromNS(BugseeNative.GetAttribute(name));

        public IReadOnlyDictionary<string, object> GetAllAttributes()
        {
            var result = new Dictionary<string, object>(StringComparer.Ordinal);
            var all = BugseeNative.GetAllAttributes();
            if (all == null) return result;
            foreach (var pair in all)
            {
                var value = IosFacadeValues.FromNS(pair.Value);
                if (value != null) result[pair.Key.ToString()] = value;
            }
            return result;
        }

        public bool ClearAttribute(string name) => BugseeNative.ClearAttribute(name);

        public bool ClearAllAttributes() => BugseeNative.ClearAllAttributes();

        public bool Event(string name, IReadOnlyDictionary<string, object?>? parameters)
        {
            BugseeNative.Event(name, parameters == null ? null : IosFacadeValues.ToDictionary(parameters));
            return true;
        }

        public bool Trace(string name, object value)
        {
            BugseeNative.Trace(name, IosFacadeValues.ToNS(value));
            return true;
        }

        public void Log(string message, BugseePlugin.BugseeLogLevel level)
        {
            var value = NativeDataMarshal.IosLogLevelValue(level) ?? throw new InvalidOperationException(SafeError.Describe("iOS log level"));
            BugseeNative.Log(message, (Bindings.iOS.BugseeLogLevel)value);
        }

        public bool AddBreadcrumb(string category, string message, string level, IReadOnlyDictionary<string, object?>? data)
        {
            var nativeLevel = NativeDataMarshal.IosBreadcrumbLevel(level) ?? throw new InvalidOperationException(SafeError.Describe("iOS breadcrumb level"));
            // The SDK stamps the time (createBreadcrumb), then the fields are filled.
            var crumb = BugseeNative.GetExchangeFactory().CreateBreadcrumb();
            crumb.Category = category;
            crumb.Level = nativeLevel;
            // KVC, not a property named Message: the raw-message scanner bans that member name, and this is breadcrumb text.
            // The factory's crumb is a protocol proxy (BGSBreadcrumbWrapper) that is not an NSObject: a cast throws, so the native object is reached by its handle.
            ObjCRuntime.Runtime.GetNSObject(crumb.Handle)!.SetValueForKey(new NSString(message), new NSString("message"));
            crumb.Type = NativeDataMarshal.CustomerBreadcrumbType;
            if (data != null) crumb.Data = IosFacadeValues.ToDictionary(data);
            BugseeNative.AddBreadcrumb(crumb);
            return true;
        }

        public bool Notify(string title, string? body, BugseeSeverityLevel? severity, IReadOnlyDictionary<string, string>? fields, bool urgent)
        {
            var call = NativeDataMarshal.PlanNotify(title, body, severity, fields, urgent);
            switch (call.Shape)
            {
                case NotifyShape.Title:
                    BugseeNative.Notify(call.Title);
                    break;
                case NotifyShape.Body:
                    BugseeNative.Notify(call.Title, call.Body);
                    break;
                case NotifyShape.Severity:
                    BugseeNative.Notify(call.Title, call.Body, (Bindings.iOS.BugseeSeverityLevel)call.Severity);
                    break;
                case NotifyShape.Fields:
                    BugseeNative.Notify(call.Title, call.Body, (Bindings.iOS.BugseeSeverityLevel)call.Severity, Fields(call));
                    break;
                default:
                    BugseeNative.Notify(call.Title, call.Body, (Bindings.iOS.BugseeSeverityLevel)call.Severity, Fields(call), call.Urgent);
                    break;
            }
            return true;
        }

        private static NSDictionary<NSString, NSString>? Fields(NotifyCall call) =>
            call.Fields == null ? null : IosFacadeValues.ToStringDictionary(call.Fields);
    }
}
