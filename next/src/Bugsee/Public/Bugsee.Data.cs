using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Facade.Data;

namespace BugseePlugin
{
    public static partial class Bugsee
    {
        /// <summary>
        /// Sets the user identifier that is attached to every report. An empty string or <c>null</c> clears it.
        /// Works before the SDK is launched.
        /// </summary>
        /// <param name="id">The identifier, for example an account id. Not validated beyond lone surrogates being replaced.</param>
        /// <remarks>Without a native SDK: the identifier is kept in memory and read back by <see cref="GetUserIdentifier"/>.</remarks>
        public static void SetUserIdentifier(string? id) =>
            Guard.Run(() => DataOperations.SetUserIdentifier(FacadeRuntime.Current, id));

        /// <summary>Returns the user identifier set with <see cref="SetUserIdentifier"/>, or <c>null</c> when none is set.</summary>
        /// <remarks>Without a native SDK: returns the in-memory value.</remarks>
        public static string? GetUserIdentifier() =>
            Guard.Run(() => DataOperations.GetUserIdentifier(FacadeRuntime.Current), (string?)null);

        /// <summary>Clears the user identifier.</summary>
        /// <remarks>Without a native SDK: clears the in-memory value.</remarks>
        public static void ClearUserIdentifier() =>
            Guard.Run(() => DataOperations.ClearUserIdentifier(FacadeRuntime.Current));

        /// <summary>The user identifier under its old name. Use <see cref="SetUserIdentifier"/> and <see cref="GetUserIdentifier"/>.</summary>
        /// <remarks>Without a native SDK: reads and writes the in-memory identifier.</remarks>
        [Obsolete("Use SetUserIdentifier and GetUserIdentifier.", false)]
        public static string? Email
        {
            get => GetUserIdentifier();
            set => SetUserIdentifier(value);
        }

        /// <summary>
        /// Sets a global attribute that is attached to every report. Values are a string (up to 1024 UTF-16 units; about
        /// 800 ASCII characters is safe on iOS), a boolean, an integer, or a finite floating point number below 2^63 in magnitude.
        /// </summary>
        /// <param name="name">Attribute name; must not be empty.</param>
        /// <param name="value">Attribute value.</param>
        /// <returns><c>true</c> when the SDK stored the value (it is read back to be sure); <c>false</c> for an invalid
        /// name or value or a value the SDK dropped. Never throws.</returns>
        /// <remarks>Without a native SDK: the valid value is kept in memory and <c>true</c> is returned.</remarks>
        public static bool SetAttribute(string name, object value) =>
            Guard.Run(() => DataOperations.SetAttribute(FacadeRuntime.Current, name, value), false);

        /// <summary>Removes one attribute.</summary>
        /// <param name="name">Attribute name.</param>
        /// <returns><c>true</c> when the call was handed to the SDK without error (the SDK gives no answer, so this does not mean it took effect); <c>false</c> for a null argument or when there is no native SDK.</returns>
        /// <remarks>Without a native SDK: removes the in-memory attribute.</remarks>
        public static bool ClearAttribute(string name) =>
            Guard.Run(() => DataOperations.ClearAttribute(FacadeRuntime.Current, name), false);

        /// <summary>Reads an attribute, or <c>null</c> when it is not set.</summary>
        /// <param name="name">Attribute name.</param>
        /// <remarks>Without a native SDK: reads the in-memory attribute.</remarks>
        public static object? GetAttribute(string name) =>
            Guard.Run(() => DataOperations.GetAttribute(FacadeRuntime.Current, name), (object?)null);

        /// <summary>Reads an attribute converted to <typeparamref name="T"/> (numbers convert when the value fits).</summary>
        /// <param name="name">Attribute name.</param>
        /// <param name="result">The converted value, or the default of <typeparamref name="T"/>.</param>
        /// <returns><c>true</c> when the attribute exists and converts.</returns>
        /// <remarks>Without a native SDK: reads the in-memory attribute.</remarks>
        public static bool GetAttribute<T>(string name, out T? result)
        {
            T? value = default;
            var ok = Guard.Run(() => DataOperations.TryGetAttribute<T>(FacadeRuntime.Current, name, out value), false);
            result = ok ? value : default;
            return ok;
        }

        /// <summary>Removes every attribute.</summary>
        /// <returns><c>true</c> when the call was handed to the SDK without error (the SDK gives no answer, so this does not mean it took effect); <c>false</c> for a null argument or when there is no native SDK.</returns>
        /// <remarks>Without a native SDK: clears the in-memory attributes.</remarks>
        public static bool ClearAllAttributes() =>
            Guard.Run(() => DataOperations.ClearAllAttributes(FacadeRuntime.Current), false);

        /// <summary>A copy of every attribute currently set.</summary>
        /// <remarks>Without a native SDK: the in-memory attributes.</remarks>
        public static IReadOnlyDictionary<string, object> GetAllAttributes() =>
            Guard.Run(() => DataOperations.GetAllAttributes(FacadeRuntime.Current), (IReadOnlyDictionary<string, object>)new Dictionary<string, object>());

        /// <summary>
        /// Records a named event with optional parameters; it appears on the report's timeline. The parameters are copied and
        /// validated: strings, booleans, finite numbers below 2^63 in magnitude, and dictionaries and lists of those, at most
        /// 16 levels deep. A payload that does not validate is dropped as a whole.
        /// </summary>
        /// <param name="name">Event name; must not be empty.</param>
        /// <param name="parameters">Optional parameters.</param>
        /// <returns><c>true</c> when the arguments validated and were handed to the SDK without error (the SDK gives no delivery answer); <c>false</c> for invalid arguments or when there is no native SDK.</returns>
        /// <remarks>Without a native SDK: the event is dropped and <c>false</c> is returned.</remarks>
        public static bool Event(string name, IDictionary<string, object>? parameters = null) =>
            Guard.Run(() => DataOperations.Event(FacadeRuntime.Current, name, parameters), false);

        /// <summary>Adds a value to a named trace (a time series on the report). The value is a string, a boolean or a finite number.</summary>
        /// <param name="name">Trace name; must not be empty.</param>
        /// <param name="value">The new value.</param>
        /// <remarks>Without a native SDK: dropped.</remarks>
        public static void Trace(string name, object value) =>
            Guard.Run(() => DataOperations.Trace(FacadeRuntime.Current, name, value));

        /// <summary>
        /// Writes an application log line to the report's console. Application log lines are always recorded; they bypass
        /// the log filter by design of the SDK.
        /// </summary>
        /// <param name="message">The message; must not be <c>null</c>.</param>
        /// <param name="level">The level; an unknown level is recorded as <see cref="BugseeLogLevel.Info"/>.</param>
        /// <remarks>Without a native SDK: dropped.</remarks>
        public static void Log(string message, BugseeLogLevel level = BugseeLogLevel.Debug) =>
            Guard.Run(() => DataOperations.Log(FacadeRuntime.Current, message, level));

        /// <summary>Adds a breadcrumb to the trail that is attached to reports.</summary>
        /// <param name="crumb">The breadcrumb; its message is required. Its properties are read once and its data is copied.</param>
        /// <returns><c>true</c> when the arguments validated and were handed to the SDK without error (the SDK gives no delivery answer); <c>false</c> for invalid arguments or when there is no native SDK.</returns>
        /// <remarks>Without a native SDK: dropped, <c>false</c>.</remarks>
        public static bool AddBreadcrumb(BugseeBreadcrumb crumb) =>
            Guard.Run(() => DataOperations.AddBreadcrumb(FacadeRuntime.Current, crumb), false);

        /// <summary>
        /// Sends a notification to the Bugsee dashboard. A notification is not a report: no bundle is uploaded.
        /// </summary>
        /// <param name="title">Title; must not be empty.</param>
        /// <param name="body">Optional text.</param>
        /// <param name="severity">Optional severity.</param>
        /// <param name="fields">Optional string fields; a <c>null</c> value rejects the call.</param>
        /// <param name="urgent">Whether the notification is urgent.</param>
        /// <returns><c>true</c> when the arguments validated and were handed to the SDK without error (the SDK gives no delivery answer); <c>false</c> for invalid arguments or when there is no native SDK.</returns>
        /// <remarks>Without a native SDK: dropped, <c>false</c>.</remarks>
        public static bool Notify(string title, string? body = null, BugseeSeverityLevel? severity = null, IReadOnlyDictionary<string, string>? fields = null, bool urgent = false) =>
            Guard.Run(() => DataOperations.Notify(FacadeRuntime.Current, title, body, severity, fields, urgent), false);
    }
}
