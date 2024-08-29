using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading.Tasks;

namespace BugseePlugin
{
    /// <summary>
    /// Bugsee
    /// </summary>
    public static class Bugsee
    {
        internal static readonly IBugsee bugseeImpl = Internals.Bugsee.GetInstance();

        /// <summary>
        /// Flag that indicates whether Bugsee handles task exceptions. If set to <code>true</code>
        /// Bugsee will handle them as crashes.
        /// </summary>
        /// <value><c>true</c> if unobserved task exceptions are handled; otherwise, <c>false</c>.</value>
        public static bool HandleTaskExceptions
        {
            get => bugseeImpl.HandleTaskExceptions;
            set => bugseeImpl.HandleTaskExceptions = value;
        }

        /// <summary>
        /// Returns instance of Bugsee which can be used in IoC and Dependency Injection.
        /// </summary>
        /// <returns></returns>
        public static IBugsee GetInstance()
        {
            return Internals.Bugsee.GetInstance();
        }

        /// <summary>
        /// Gets or sets the email.
        /// </summary>
        /// <value>The email</value>
        public static string? Email
        {
            get => bugseeImpl.Email;
            set => bugseeImpl.Email = value;
        }

        /// <summary>
        /// Gets the object that lets you configure the appearance of built-in
        /// Bugsee UI elements.
        /// </summary>
        /// <value>The appearance.</value>
        public static IBugseeAppearance Appearance
        {
            get => bugseeImpl.Appearance;
        }

        /// <summary>
        /// Assert the specified condition, description and location.
        /// </summary>
        /// <returns>The assert.</returns>
        /// <param name="condition">Condition to assert</param>
        /// <param name="description">Description for assertion</param>
        /// <param name="location">Assertion location</param>
        public static void Assert(bool condition, string description = "", string location = "")
        {
            bugseeImpl.Assert(condition, description, location);
        }

        /// <summary>
        /// Clears all previously set attributes.
        /// </summary>
        /// <returns><c>true</c>, if all attributes was cleared, <c>false</c> otherwise.</returns>
        public static bool ClearAllAttributes()
        {
            return bugseeImpl.ClearAllAttributes();
        }

        /// <summary>
        /// Clears the specified attribute.
        /// </summary>
        /// <returns><c>true</c>, if attribute was cleared, <c>false</c> otherwise.</returns>
        /// <param name="name">Attribute name</param>
        public static bool ClearAttribute(string name)
        {
            return bugseeImpl.ClearAttribute(name);
        }

        /// <summary>
        /// Register specified event
        /// </summary>
        /// <param name="name">Event name</param>
        /// <param name="parameters">Optional event parameters</param>
        public static void Event(string name, IDictionary<string, object>? parameters = null)
        {
            bugseeImpl.Event(name, parameters);
        }

        /// <summary>
        /// Get specified attribute value
        /// </summary>
        /// <returns>Value associated with provided attribute name</returns>
        /// <param name="name">Attribute name</param>
        public static object? GetAttribute(string name)
        {
            return bugseeImpl.GetAttribute(name);
        }

        /// <summary>
        /// Attempts to get and cast specified attribute value to provided type.
        /// </summary>
        /// <returns><c>true</c>, if attribute was gotten and casted, <c>false</c> otherwise.</returns>
        /// <param name="name">Attribute name</param>
        /// <param name="result">Attribute value casted to provided type</param>
        /// <typeparam name="T">The type atrribute value must be casted to</typeparam>
        public static bool GetAttribute<T>(string name, out T? result)
        {
            return bugseeImpl.GetAttribute<T>(name, out result);
        }

        /// <summary>
        /// Launch Bugsee with context provider, application token and launch options. Use this method if you
        /// launch Bugsee from a non-application startup sequence (e.g. from already running Android activity).
        /// <para>
        /// Specifically for Android, you can use this method to provide an Activity as a context (current
        /// activity must be returned as the result of executing contextProvider), if you launch
        /// Bugsee after some user interaction within already running Activity.
        /// </para>
        /// <para>
        /// On iOS, this method variant falls back to the default Launch method.
        /// </para>
        /// </summary>
        /// <param name="contextProvider"></param>
        /// <param name="appToken"></param>
        /// <param name="options"></param>
        public static void Launch(BugseeLaunchContextProviderHandler contextProvider, string appToken, IBugseeLaunchOptions? options = null)
        {
            bugseeImpl.Launch(contextProvider, appToken, options);
        }

        /// <summary>
        /// Launch Bugsee with provided application token and launch options.
        /// </summary>
        /// <param name="appToken">Application token</param>
        /// <param name="options">Launch options. Provide IOSLaunchOptions instance for iOS app and AndroidLaunchOptions for Android app.</param>
        public static void Launch(string appToken, BugseeLaunchOptions? options = null)
        {
            bugseeImpl.Launch(appToken, options);
        }

        /// <summary>
        /// Stops previously launched/re-launched session.
        /// </summary>
        /// <returns>The stop.</returns>
        public static Task Stop()
        {
            return bugseeImpl.Stop();
        }

        /// <summary>
        /// Stops previously launched/re-launched session and starts
        /// a new one with the provided options.
        /// </summary>
        /// <param name="options">Options.</param>
        public static void Relaunch(BugseeLaunchOptions options)
        {
            bugseeImpl.Relaunch(options);
        }

        /// <summary>
        /// Delete all the collected data stored in the files on the disk. Recording must
        /// be stopped via <code>Stop()</code> before calling this method.
        /// </summary>
        public static Task<bool> DeleteCollectedDataOnDevice()
        {
            return bugseeImpl.DeleteCollectedDataOnDevice();
        }

        /// <summary>
        /// Log specified message. It will be available in "Console" tab in Bugsee dashboard.
        /// </summary>
        /// <param name="message">Message to log</param>
        /// <param name="level">Logging level for the message</param>
        public static void Log(string message, BugseeLogLevel level = BugseeLogLevel.Debug)
        {
            bugseeImpl.Log(message, level);
        }

        /// <summary>
        /// Log specified handled exception.
        /// </summary>
        /// <param name="e">Exception to log</param>
        public static void LogException(Exception e)
        {
            bugseeImpl.LogException(e);
        }

        /// <summary>
        /// Sets the log filter.
        /// </summary>
        /// <param name="handler">Handler.</param>
        public static void SetLogFilter(BugseeLogEventFilterHandler handler)
        {
            bugseeImpl.SetLogFilter(handler);
        }

        /// <summary>
        /// Sets the lifecycle events handler
        /// </summary>
        /// <param name="handler"></param>
        public static void SetLifecycleEventHandler(BugseeLifecycleEventHandler handler)
        {
            bugseeImpl.SetLifecycleEventHandler(handler);
        }

        /// <summary>
        /// Stop video recording.
        /// </summary>
        public static void Pause()
        {
            bugseeImpl.Pause();
        }

        /// <summary>
        /// Resume video recording.
        /// </summary>
        public static void Resume()
        {
            bugseeImpl.Resume();
        }

        /// <summary>
        /// Register attachments handler that will be called each time report is about to be sent.
        /// </summary>
        /// <param name="handler">Handler to register</param>
        public static void SetAttachmentsHandler(BugseeAttachmentsHandler handler)
        {
            bugseeImpl.SetAttachmentsHandler(handler);
        }

        /// <summary>
        /// Creates custom attribute with specified name and value, if it does not exist,
        /// or overwrites existing one.
        /// </summary>
        /// <returns><c>true</c>, if attribute was set, <c>false</c> otherwise.</returns>
        /// <param name="name">Attribute name</param>
        /// <param name="value">Attribute value</param>
        public static bool SetAttribute(string name, object value)
        {
            return bugseeImpl.SetAttribute(name, value);
        }

        /// <summary>
        /// Replaces default greeting message for feedback feature with provided one.
        /// </summary>
        /// <param name="message">Message.</param>
        public static void SetFeedbackGreetingMessage(string message)
        {
            bugseeImpl.SetFeedbackGreetingMessage(message);
        }

        /// <summary>
        /// Registers user handler to process all captured network events. It's quite handy when
        /// you need to filter or redact particular requests and/or their attributes.
        /// </summary>
        /// <param name="handler">Handler.</param>
        public static void SetNetworkEventFilter(BugseeNetworkEventFilterHandler handler)
        {
            bugseeImpl.SetNetworkEventFilter(handler);
        }

        /// <summary>
        /// Displays Bugsee feedback UI.
        /// </summary>
        public static void ShowFeedbackUI()
        {
            bugseeImpl.ShowFeedbackUI();
        }

        /// <summary>
        /// Register handler that is invoked when there are unread messages in feedback chat.
        /// </summary>
        /// <param name="handler">Handler to register</param>
        public static void SetNewFeedbackMessagesHandler(BugseeNewFeedbackMessagesHandler handler)
        {
            bugseeImpl.SetNewFeedbackMessagesHandler(handler);
        }

        /// <summary>
        /// Display the send report UI.
        /// </summary>
        /// <param name="summary">Summary to prefill</param>
        /// <param name="description">Description to prefill</param>
        /// <param name="severity">Severity to prefill</param>
        public static void ShowReport(string summary = "", string description = "", BugseeSeverityLevel? severity = null)
        {
            bugseeImpl.ShowReport(summary, description, severity);
        }

        /// <summary>
        /// Add new value to the specified trace
        /// </summary>
        /// <param name="name">Name of the trace</param>
        /// <param name="value">New value for the specified trace</param>
        public static void Trace(string name, object value)
        {
            bugseeImpl.Trace(name, value);
        }

        /// <summary>
        /// Schedules report uploading without displaying reporting UI to the user. Can
        /// be used with your own UI.
        /// </summary>
        /// <param name="summary">Report summary</param>
        /// <param name="description">Report description</param>
        /// <param name="severity">Report severity</param>
        public static void Upload(string summary, string description = "", BugseeSeverityLevel severity = BugseeSeverityLevel.High)
        {
            bugseeImpl.Upload(summary, description, severity);
        }

        /// <summary>
        /// Triggers bug report creation. The created report object can be modified
        /// before uploading it to the server via Upload().
        /// </summary>
        /// <param name="reportCreationHandler"></param>
        public static void CreateReport(BugseeExtendedReportCreationHandler reportCreationHandler)
        {
            bugseeImpl.CreateReport(reportCreationHandler);
        }

        /// <summary>
        /// Uploads the specified report to the server.
        /// </summary>
        /// <param name="report"></param>
        public static void Upload(IBugseeExtendedReport report)
        {
            bugseeImpl.Upload(report);
        }

        /// <summary>
        /// Provides special implementation of HttpMessageHandler that allows Bugsee
        /// to capture all passing network requests.
        /// </summary>
        /// <returns>Special Bugsee wrapped HttpMessageHandler</returns>
        public static System.Net.Http.HttpMessageHandler GetHttpMessageHandler()
        {
            return new Internals.Net.Wrappers.BugseeHttpClientHandlerWrapper();
        }

        /// <summary>
        /// Wraps passed HttpMessageHandler instance and returns it.
        /// </summary>
        /// <returns>The http message handler.</returns>
        /// <param name="handlerToWrap">Handler to wrap.</param>
        public static System.Net.Http.HttpMessageHandler GetHttpMessageHandler(HttpMessageHandler handlerToWrap)
        {
            return new Internals.Net.Wrappers.BugseeHttpClientHandlerWrapper(handlerToWrap);
        }

        /// <summary>
        /// Adds the secure rect.
        /// </summary>
        /// <param name="rect">Rect.</param>
        public static void AddSecureRect(IBugseeSecureRect rect)
        {
            bugseeImpl.AddSecureRect(rect);
        }

        /// <summary>
        /// Removes the secure rect.
        /// </summary>
        /// <param name="rect">Rect.</param>
        public static void RemoveSecureRect(IBugseeSecureRect rect)
        {
            bugseeImpl.RemoveSecureRect(rect);
        }

        /// <summary>
        /// Gets all secure rects.
        /// </summary>
        /// <returns>The all secure rects.</returns>
        public static IBugseeSecureRect[] GetAllSecureRects()
        {
            return bugseeImpl.GetAllSecureRects();
        }

        /// <summary>
        /// Removes all secure rects.
        /// </summary>
        public static void RemoveAllSecureRects()
        {
            bugseeImpl.RemoveAllSecureRects();
        }

        /// <summary>
        /// Set the flags that controls whether keyboard is reocrded on video.
        /// </summary>
        /// <param name="isVisible">If set to <c>true</c> is visible.</param>
        public static void SetKeyboardVisibility(bool isVisible)
        {
            bugseeImpl.SetKeyboardVisibility(isVisible);
        }

        /// <summary>
        /// Captures view hierarchy currently displayed on the screen
        /// </summary>
        public static void CaptureViewHierarchy()
        {
            bugseeImpl.CaptureViewHierarchy();
        }
    }
}
