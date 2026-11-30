using System;
using System.Collections.Generic;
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
            var sanitized = SurrogateSanitizer.Sanitize(id);
            rt.Data.SetUserIdentifier(UserIdentifierMapping.ToNative(sanitized));
        }

        public static string? GetUserIdentifier(FacadeRuntime rt) =>
            UserIdentifierMapping.FromNative(rt.Data.GetUserIdentifier());

        public static void ClearUserIdentifier(FacadeRuntime rt) => rt.Data.ClearUserIdentifier();

        public static bool SetAttribute(FacadeRuntime rt, string? name, object? value)
        {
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

        public static bool Event(FacadeRuntime rt, string? name, IDictionary<string, object?>? parameters)
        {
            if (string.IsNullOrEmpty(name))
            {
                return Guard.InvalidArgument("name");
            }
            if (!PayloadCopier.TryCopy(parameters, out var copy))
            {
                return Guard.InvalidArgument("parameters");
            }

            var accepted = rt.Data.Event(SurrogateSanitizer.Sanitize(name)!, copy);
            rt.NoteDropped("Event");
            return accepted;
        }

        public static void Trace(FacadeRuntime rt, string? name, object? value)
        {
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
            if (message == null)
            {
                Guard.InvalidArgument("message");
                return;
            }

            rt.Data.Log(SurrogateSanitizer.Sanitize(message)!, NormalizeLevel(level));
            rt.NoteDropped("Log");
        }

        /// <summary>An unknown level (including <see cref="BugseeLogLevel.Invalid"/>) is recorded as Info, like the previous SDK.</summary>
        public static BugseeLogLevel NormalizeLevel(BugseeLogLevel level) =>
            level != BugseeLogLevel.Invalid && Enum.IsDefined(typeof(BugseeLogLevel), level) ? level : BugseeLogLevel.Info;

        public static bool AddBreadcrumb(FacadeRuntime rt, BugseeBreadcrumb? crumb) => false;

        public static bool Notify(FacadeRuntime rt, string? title, string? body, BugseeSeverityLevel? severity, IReadOnlyDictionary<string, string>? fields, bool urgent) => false;
    }
}
