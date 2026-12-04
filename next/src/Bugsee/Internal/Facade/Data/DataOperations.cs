using System;
using System.Collections.Generic;
using System.Linq;
using BugseePlugin.Internal.Channel;
using BugseePlugin.Internal.Facade.Capture;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Safety;

namespace BugseePlugin.Internal.Facade.Data
{
    /// <summary>
    /// The managed core of the data area: validates and normalises what the app passed, calls the native seam inline
    /// (never posted, design rule 6) and maps the answer back. Public members wrap these in <see cref="Guard"/>, so
    /// nothing here needs to catch. Warnings name parameters, never values (privacy rule).
    /// </summary>
    internal static class DataOperations
    {
        public static void SetUserIdentifier(FacadeRuntime rt, string? id)
        {
            var native = UserIdentifierMapping.ToNative(SurrogateSanitizer.Sanitize(id));
            // After a user stop nothing is kept for a later launch (ProductionGate), but null/empty is a clear and a clear is never discarded.
            if (native != null && rt.Recording.Refuse()) return;
            rt.Data.SetUserIdentifier(native);
        }

        public static string? GetUserIdentifier(FacadeRuntime rt) =>
            UserIdentifierMapping.FromNative(rt.Data.GetUserIdentifier());

        public static void ClearUserIdentifier(FacadeRuntime rt) => rt.Data.ClearUserIdentifier();

        public static bool SetAttribute(FacadeRuntime rt, string? name, object? value)
        {
            if (rt.Recording.Refuse()) return false;
            var check = AttributeValidator.Validate(name, value);
            if (!check.IsValid)
            {
                return Guard.InvalidArgument(check.Reason == AttributeRejection.NameMissing ? "name" : "value");
            }

            var cleanName = SurrogateSanitizer.Sanitize(name)!;
            var cleanValue = value is string text ? SurrogateSanitizer.Sanitize(text)! : value!;
            var native = rt.Data;
            if (!native.SetAttribute(cleanName, cleanValue))
            {
                return false;
            }

            var verified = AttributeReadBack.Verify(cleanName, cleanValue, () => native.GetAttribute(cleanName), native.AttributesWidenFloats);
            if (!verified.Verified)
            {
                FacadeDiagnostics.Warn("SetAttribute: the native SDK did not keep the value (it may exceed a platform limit); the call returned false.");
                return false;
            }
            return true;
        }

        public static object? GetAttribute(FacadeRuntime rt, string? name)
        {
            if (string.IsNullOrEmpty(name))
            {
                Guard.InvalidArgument("name");
                return null;
            }
            return rt.Data.GetAttribute(SurrogateSanitizer.Sanitize(name)!);
        }

        public static bool TryGetAttribute<T>(FacadeRuntime rt, string? name, out T? result)
        {
            result = default;
            var value = GetAttribute(rt, name);
            return value != null && AttributeConversion.TryConvert(value, out result);
        }

        public static IReadOnlyDictionary<string, object> GetAllAttributes(FacadeRuntime rt) =>
            new Dictionary<string, object>(rt.Data.GetAllAttributes(), System.StringComparer.Ordinal);

        public static bool ClearAttribute(FacadeRuntime rt, string? name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return Guard.InvalidArgument("name");
            }
            return rt.Data.ClearAttribute(SurrogateSanitizer.Sanitize(name)!);
        }

        public static bool ClearAllAttributes(FacadeRuntime rt) => rt.Data.ClearAllAttributes();

        public static bool Event(FacadeRuntime rt, string? name, IDictionary<string, object>? parameters)
        {
            if (rt.Recording.Refuse()) return false;
            if (string.IsNullOrEmpty(name))
            {
                return Guard.InvalidArgument("name");
            }
            if (!PayloadCopier.TryCopy(parameters?.Select(kv => new KeyValuePair<string, object?>(kv.Key, kv.Value)), out var copy))
            {
                return Guard.InvalidArgument("parameters");
            }

            var accepted = rt.Data.Event(SurrogateSanitizer.Sanitize(name)!, copy);
            rt.NoteDropped("Event");
            return accepted;
        }

        public static void Trace(FacadeRuntime rt, string? name, object? value)
        {
            if (rt.Recording.Refuse()) return;
            if (string.IsNullOrEmpty(name))
            {
                Guard.InvalidArgument("name");
                return;
            }
            if (!AttributeValidator.Validate(name, value).IsValid)
            {
                Guard.InvalidArgument("value");
                return;
            }

            rt.Data.Trace(SurrogateSanitizer.Sanitize(name)!, value is string text ? SurrogateSanitizer.Sanitize(text)! : value!);
            rt.NoteDropped("Trace");
        }

        public static void Log(FacadeRuntime rt, string? message, BugseeLogLevel level)
        {
            if (rt.Recording.Refuse()) return;
            if (message == null)
            {
                Guard.InvalidArgument("message");
                return;
            }

            var text = SurrogateSanitizer.Sanitize(message)!;
            var normalized = NormalizeLevel(level);
            // The app's SetLogFilter must see this line too. Where the SDK does not run it for Bugsee.Log (Android) the wrapper does,
            // before the line reaches the SDK, so an unredacted secret never enters a report.
            rt.CaptureEngine.FilterExplicitLog(text, CaptureConversions.ToChannelLevel(normalized), kept =>
            {
                if (kept == null || kept.Text == null)
                {
                    return;
                }
                rt.Data.Log(kept.Text, kept.Level.HasValue ? CaptureConversions.FromChannelLevel(kept.Level) : normalized);
                rt.NoteDropped("Log");
            });
        }

        /// <summary>An unknown level (including <see cref="BugseeLogLevel.Invalid"/>) is recorded as Info, like the previous SDK.</summary>
        public static BugseeLogLevel NormalizeLevel(BugseeLogLevel level) =>
            level != BugseeLogLevel.Invalid && Enum.IsDefined(typeof(BugseeLogLevel), level) ? level : BugseeLogLevel.Info;

        public static bool AddBreadcrumb(FacadeRuntime rt, BugseeBreadcrumb? crumb)
        {
            if (rt.Recording.Refuse()) return false;
            if (crumb == null)
            {
                return Guard.InvalidArgument("crumb");
            }

            // read every property exactly once: the object is mutable and the app may change it from another thread
            var text = crumb.Text;
            var category = crumb.Category;
            var levelName = BreadcrumbLevelNames.ToName(crumb.Level);
            var data = crumb.Data;
            if (text == null || levelName == null || !PayloadCopier.TryCopy(data, out var copy))
            {
                return Guard.InvalidArgument("crumb");
            }

            var accepted = rt.Data.AddBreadcrumb(
                SurrogateSanitizer.Sanitize(category) ?? string.Empty,
                SurrogateSanitizer.Sanitize(text)!,
                levelName,
                copy);
            rt.NoteDropped("AddBreadcrumb");
            return accepted;
        }

        public static bool Notify(FacadeRuntime rt, string? title, string? body, BugseeSeverityLevel? severity, IReadOnlyDictionary<string, string>? fields, bool urgent)
        {
            if (rt.Recording.Refuse()) return false;
            if (string.IsNullOrEmpty(title))
            {
                return Guard.InvalidArgument("title");
            }
            if (severity.HasValue && !Enum.IsDefined(typeof(BugseeSeverityLevel), severity.Value))
            {
                return Guard.InvalidArgument("severity");
            }
            if (!TryCopyFields(fields, out var copy))
            {
                return Guard.InvalidArgument("fields");
            }

            var accepted = rt.Data.Notify(SurrogateSanitizer.Sanitize(title)!, SurrogateSanitizer.Sanitize(body), severity, copy, urgent);
            rt.NoteDropped("Notify");
            return accepted;
        }

        private static bool TryCopyFields(IReadOnlyDictionary<string, string>? fields, out IReadOnlyDictionary<string, string>? copy)
        {
            copy = null;
            if (fields == null)
            {
                return true;
            }

            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var pair in fields)
            {
                if (string.IsNullOrEmpty(pair.Key) || pair.Value == null)
                {
                    return false;
                }
                var key = SurrogateSanitizer.Sanitize(pair.Key)!;
                if (result.ContainsKey(key))
                {
                    return false;
                }
                result[key] = SurrogateSanitizer.Sanitize(pair.Value)!;
            }
            copy = result;
            return true;
        }
    }
}
