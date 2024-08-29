using System;
using System.Collections.Generic;
using System.Threading.Tasks;


namespace BugseePlugin
{
    /// <summary>
    /// Bugsee
    /// </summary>
    public interface IBugsee
    {
        #region Manipulation

        /// <summary>
        /// Launch Bugsee with provided application token and launch options.
        /// </summary>
        /// <param name="appToken">Application token</param>
        /// <param name="options">Launch options. Provide IOSLaunchOptions instance for iOS app and AndroidLaunchOptions for Android app.</param>
        void Launch(string appToken, IBugseeLaunchOptions? options = null);
        /// <summary>
        /// Launch Bugsee with the context provider, application token and launch options.
        /// </summary>
        /// <param name="contextProvider"></param>
        /// <param name="appToken"></param>
        /// <param name="options"></param>
        void Launch(BugseeLaunchContextProviderHandler contextProvider, string appToken, IBugseeLaunchOptions? options = null);
        /// <summary>
        /// Stop video recording.
        /// </summary>
        void Pause();
        /// <summary>
        /// Resume video recording.
        /// </summary>
        void Resume();
        // bool Launched { get; }
        /// <summary>
        /// Stops previously launched/re-launched session.
        /// </summary>
        /// <returns>Task that is completed once the session is stopped internally</returns>
        Task Stop();
        /// <summary>
        /// Stops previously launched/re-launched session and starts
        /// a new one with the provided options.
        /// </summary>
        /// <param name="options">Options.</param>
        void Relaunch(IBugseeLaunchOptions options);

        /// <summary>
        /// Delete all the collected data stored in the files on the disk. Recording must
        /// be stopped via <code>Stop()</code> before calling this method.
        /// </summary>
        Task<bool> DeleteCollectedDataOnDevice();

        #endregion

        #region Reporting

        /// <summary>
        /// Display the send report UI.
        /// </summary>
        /// <param name="summary">Summary to prefill</param>
        /// <param name="description">Description to prefill</param>
        /// <param name="severity">Severity to prefill</param>
        void ShowReport(string summary = "", string description = "", BugseeSeverityLevel? severity = null);
        /// <summary>
        /// Schedules report uploading without displaying reporting UI to the user. Can
        /// be used with your own UI.
        /// </summary>
        /// <param name="summary">Report summary</param>
        /// <param name="description">Report description</param>
        /// <param name="severity">Report severity</param>
        void Upload(string summary = "", string description = "", BugseeSeverityLevel? severity = null);

        /// <summary>
        /// Triggers bug report creation. The created report object can be modified
        /// before uploading it to the server via Upload().
        /// </summary>
        /// <param name="reportCreationHandler"></param>
        void CreateReport(BugseeExtendedReportCreationHandler reportCreationHandler);

        /// <summary>
        /// Uploads the specified report to the server.
        /// </summary>
        /// <param name="report"></param>
        void Upload(IBugseeExtendedReport report);

        #endregion

        #region Privacy

        /// <summary>
        /// Adds the secure rect.
        /// </summary>
        /// <param name="rect">Rect.</param>
        void AddSecureRect(IBugseeSecureRect rect);
        /// <summary>
        /// Removes the secure rect.
        /// </summary>
        /// <param name="rect">Rect.</param>
        void RemoveSecureRect(IBugseeSecureRect rect);
        /// <summary>
        /// Gets all secure rects.
        /// </summary>
        /// <returns>The all secure rects.</returns>
        IBugseeSecureRect[] GetAllSecureRects();
        /// <summary>
        /// Removes all secure rects.
        /// </summary>
        void RemoveAllSecureRects();
        /// <summary>
        /// Set the flags that controls whether keyboard is reocrded on video
        /// </summary>
        /// <param name="isVisible">If set to <c>true</c> is visible.</param>
        void SetKeyboardVisibility(bool isVisible);

        #endregion

        #region Traces, Events & Logging

        /// <summary>
        /// Register specified event
        /// </summary>
        /// <param name="name">Event name</param>
        /// <param name="parameters">Optional event parameters</param>
        void Event(string name, IDictionary<string, object>? parameters = null);
        /// <summary>
        /// Add new value to the specified trace
        /// </summary>
        /// <param name="name">Name of the trace</param>
        /// <param name="value">New value for the specified trace</param>
        void Trace(string name, object value);
        /// <summary>
        /// Log specified message. It will be available in "Console" tab in Bugsee dashboard.
        /// </summary>
        /// <param name="message">Message to log</param>
        /// <param name="level">Logging level for the message</param>
        void Log(string message, BugseeLogLevel level = BugseeLogLevel.Debug);
        /// <summary>
        /// Log specified handled exception.
        /// </summary>
        /// <param name="e">Exception to log</param>
        void LogException(Exception e);
        /// <summary>
        /// Sets the log filter.
        /// </summary>
        /// <param name="handler">Handler.</param>
        void SetLogFilter(BugseeLogEventFilterHandler handler);
        /// <summary>
        /// Sets the lifecycle events handler
        /// </summary>
        /// <param name="handler"></param>
        void SetLifecycleEventHandler(BugseeLifecycleEventHandler handler);

        #endregion

        #region Feedback

        /// <summary>
        /// Displays Bugsee feedback UI.
        /// </summary>
        void ShowFeedbackUI();
        /// <summary>
        /// Replaces default greeting message for feedback feature with provided one.
        /// </summary>
        /// <param name="message">Message.</param>
        void SetFeedbackGreetingMessage(string message);
        /// <summary>
        /// Register handler that is invoked when there are unread messages in feedback chat.
        /// </summary>
        /// <param name="handler">Handler to register</param>
        void SetNewFeedbackMessagesHandler(BugseeNewFeedbackMessagesHandler handler);

        #endregion

        #region Assertion

        /// <summary>
        /// Assert the specified condition, description and location.
        /// </summary>
        /// <returns>The assert.</returns>
        /// <param name="condition">Condition to assert</param>
        /// <param name="description">Description for assertion</param>
        /// <param name="location">Assertion location</param>
        void Assert(bool condition, string description = "", string location = "");

        #endregion

        #region Attributes

        /// <summary>
        /// Creates custom attribute with specified name and value, if it does not exist,
        /// or overwrites existing one.
        /// </summary>
        /// <returns><c>true</c>, if attribute was set, <c>false</c> otherwise.</returns>
        /// <param name="name">Attribute name</param>
        /// <param name="value">Attribute value</param>
        bool SetAttribute(string name, object value);
        /// <summary>
        /// Clears the specified attribute.
        /// </summary>
        /// <returns><c>true</c>, if attribute was cleared, <c>false</c> otherwise.</returns>
        /// <param name="name">Attribute name</param>
        bool ClearAttribute(string name);
        /// <summary>
        /// Get specified attribute value
        /// </summary>
        /// <returns>Value associated with provided attribute name</returns>
        /// <param name="name">Attribute name</param>
        object? GetAttribute(string name);
        /// <summary>
        /// Attempts to get and cast specified attribute value to provided type.
        /// </summary>
        /// <returns><c>true</c>, if attribute was gotten and casted, <c>false</c> otherwise.</returns>
        /// <param name="name">Attribute name</param>
        /// <param name="result">Attribute value casted to provided type</param>
        /// <typeparam name="T">The type atrribute value must be casted to</typeparam>
        bool GetAttribute<T>(string name, out T? result);
        /// <summary>
        /// Clears all previously set attributes.
        /// </summary>
        /// <returns><c>true</c>, if all attributes was cleared, <c>false</c> otherwise.</returns>
        bool ClearAllAttributes();

        #endregion

        #region Attachments

        /// <summary>
        /// Register attachments handler that will be called each time report is about to be sent.
        /// </summary>
        /// <param name="handler">Handler to register</param>
        void SetAttachmentsHandler(BugseeAttachmentsHandler handler);

        #endregion

        #region Networking

        /// <summary>
        /// Registers user handler to process all captured network events. It's quite handy when
        /// you need to filter or redact particular requests and/or their attributes.
        /// </summary>
        /// <param name="handler">Handler.</param>
        void SetNetworkEventFilter(BugseeNetworkEventFilterHandler handler);

        #endregion

        #region Information

        /// <summary>
        /// Gets or sets the email.
        /// </summary>
        /// <value>The email.</value>
        string? Email { get; set; }

        #endregion

        #region Appearance

        /// <summary>
        /// Appearance settings for the built-in Bugsee UI
        /// </summary>
        IBugseeAppearance Appearance { get; }

        #endregion

        #region Options

        /// <summary>
        /// Option which controls whether Bugsee intercepts unahdled task
        /// exceptions
        /// </summary>
        bool HandleTaskExceptions { get; set; }

        #endregion

        #region View hierarchy

        void CaptureViewHierarchy();

        #endregion
    }
}
