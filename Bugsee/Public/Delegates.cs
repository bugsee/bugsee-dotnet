using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;


namespace BugseePlugin
{
    /// <summary>
    /// Attachments handler delegate.
    /// </summary>
    public delegate IList<IBugseeAttachment> BugseeAttachmentsHandler(IBugseeReport report);

    /// <summary>
    /// Network event filter decision handler delegate.
    /// </summary>
    public delegate void BugseeNetworkEventFilterDecisionHandler(IBugseeNetworkEvent networkEvent);

    /// <summary>
    /// Network event filter handler delegate.
    /// </summary>
    public delegate void BugseeNetworkEventFilterHandler(IBugseeNetworkEvent networkEvent, BugseeNetworkEventFilterDecisionHandler result);

    /// <summary>
    /// Bugsee log event filter decision handler.
    /// </summary>
    public delegate void BugseeLogEventFilterDecisionHandler(IBugseeLogEvent logEvent);

    /// <summary>
    /// Bugsee log event filter handler.
    /// </summary>
    public delegate void BugseeLogEventFilterHandler(IBugseeLogEvent logEvent, BugseeLogEventFilterDecisionHandler result);

    /// <summary>
    /// New feedback messages handler.
    /// </summary>
    public delegate void BugseeNewFeedbackMessagesHandler(string[] messages);

    /// <summary>
    /// Bugsee lifecycle event handler
    /// </summary>
    /// <param name="eventType"></param>
    public delegate void BugseeLifecycleEventHandler(BugseeLifecycleEventType eventType);

    /// <summary>
    /// Handler which is used to provide the launch context for Bugsee. This
    /// is usually used for Android to provide Activity or Application as
    /// the context.
    /// </summary>
    /// <returns></returns>
    public delegate Object BugseeLaunchContextProviderHandler();

    /// <summary>
    /// 
    /// </summary>
    /// <param name="success"></param>
    public delegate void CollectedDataDeletionEventHandler(bool success);

    /// <summary>
    /// Handler which is used as the callback for the bug report creation.
    /// </summary>
    /// <param name="report"></param>
    public delegate void BugseeExtendedReportCreationHandler(IBugseeExtendedReport? report);

    /// <summary>
    /// Used to notify listeners about network request/response data availablity
    /// </summary>
    internal delegate void BugseeNetworkEventBodyCapturedHandler(bool isOverflowed, byte[]? data, long totalLength);
}
