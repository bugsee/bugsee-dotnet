using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Foundation;
using CoreFoundation;
using Bindings = BugseePlugin.iOS.Bindings;
using ObjCRuntime;
using NativeBugsee = BugseePlugin.iOS.Bindings.Bugsee;
using BugseePlugin.Internals.Net;
using System.Linq;

namespace BugseePlugin.Internals
{
    internal partial class Bugsee
    {
        private static readonly BugseeManagedDelegate managedDelegate = new BugseeManagedDelegate();
        private BugseeNetworkEventFilterHandler? networkHandler = null;

        private void InitPlatform()
        {
            NativeBugsee.SharedInstance?.SetExceptionSerializerCallback(SerializeException);
            BugseeNetworkEventLogger.SetNetworkEventRegistrationHandler(RegisterNetworkEventInternal);
        }


        public bool HandleTaskExceptions
        {
            get => NativeBugsee.SharedInstance?.HandleTaskExceptions ?? false;
            set
            {
                if (NativeBugsee.SharedInstance != null)
                {
                    NativeBugsee.SharedInstance.HandleTaskExceptions = value;
                }
            }
        }

        public void Assert(bool condition, string description = "", string location = "")
        {
            if (!condition)
            {
                NativeBugsee.LogAssert(description, location);
            }
        }

        #region Manipulation

        public void Launch(BugseeLaunchContextProviderHandler contextProvider, string appToken, IBugseeLaunchOptions? options = null)
        {
            Launch(appToken, options);
        }

        public void Launch(string appToken, IBugseeLaunchOptions? options = null)
        {
            if (NativeBugsee.SharedInstance != null)
            {
                NativeBugsee.SharedInstance.Delegate = managedDelegate;
            }

            var serializedOptions = InitAndTransformOptionsInternal(options, IOSLaunchOptions.GetDefaultOptions());
            NativeBugsee.SharedInstance?.Launch(appToken, serializedOptions);
        }

        public Task Stop()
        {
            return NativeBugsee.SharedInstance?.Stop() ?? Task.CompletedTask;
        }

        public void Relaunch(IBugseeLaunchOptions options)
        {
            var serializedOptions = InitAndTransformOptionsInternal(options ?? lastLaunchOptions, IOSLaunchOptions.GetDefaultOptions());
            NativeBugsee.SharedInstance?.Relaunch(serializedOptions);
        }

        public Task<bool> DeleteCollectedDataOnDevice()
        {
            var t = new TaskCompletionSource<bool>();

            NativeBugsee.DeleteCollectedDataOnDevice((success) => t.SetResult(success));

            return t.Task;
        }

        public void Pause()
        {
            NativeBugsee.Pause();
        }

        public void Resume()
        {
            NativeBugsee.Resume();
        }

        #endregion

        #region Privacy

        public void AddSecureRect(IBugseeSecureRect rect)
        {
            if (rect != null)
            {
                NativeBugsee.AddSecureRect(Utils.ToNativeIosRect(rect));
            }
        }

        public IBugseeSecureRect[] GetAllSecureRects()
        {
            NSArray? rawRects = NativeBugsee.GetAllSecureRects();

            if ((rawRects != null) && (rawRects.Count > 0))
            {
                var resultRects = new BugseeSecureRect[rawRects.Count];

                for (int i = 0; i < resultRects.Length; ++i)
                {
                    var cgrValue = rawRects.GetItem<NSValue>((nuint)i);
                    var cgRect = cgrValue.CGRectValue;

                    resultRects[i] = new BugseeSecureRect((int)cgRect.X, (int)cgRect.Y, (int)cgRect.Width, (int)cgRect.Height);
                }

                return resultRects;
            }

            return new BugseeSecureRect[] { };
        }

        public void RemoveAllSecureRects()
        {
            NativeBugsee.RemoveAllSecureRects();
        }

        public void RemoveSecureRect(IBugseeSecureRect rect)
        {
            NativeBugsee.RemoveSecureRect(Utils.ToNativeIosRect(rect));
        }

        public void SetKeyboardVisibility(bool isVisible)
        {
            NativeBugsee.HideKeyboard(!isVisible);
        }

        #endregion

        #region Events, Traces & Logging

        public void Trace(string name, object value)
        {
            if (!string.IsNullOrEmpty(name) && (value != null))
            {
                var nsValue = Utils.ToNativeObject(value);

                if (nsValue != null)
                {
                    NativeBugsee.TraceKey(name, nsValue);
                }
            }
        }

        public void Event(string name, IDictionary<string, object>? parameters = null)
        {
            if (!string.IsNullOrEmpty(name))
            {
                if (parameters != null)
                {
                    var nsParamsDict = Bindings.Utils.ToNSDictionary(parameters);
                    if (nsParamsDict != null)
                    {
                        NativeBugsee.RegisterEvent(name, nsParamsDict);
                        return;
                    }
                }

                NativeBugsee.RegisterEvent(name);
            }
        }

        public void Log(string message, BugseeLogLevel level = BugseeLogLevel.Debug)
        {
            if (message != null)
            {
                NativeBugsee.Log(message, (BugseePlugin.iOS.Bindings.BugseeLogLevel)level);
            }
        }

        public void LogException(Exception e)
        {
            if (e != null)
            {
                var name = "DotnetManagedException";
                var reason = SerializeException(e);

                NativeBugsee.LogException(name, reason, null, null);
            }
        }

        public void SetLogFilter(BugseeLogEventFilterHandler handler)
        {
            managedDelegate.SetLogHandler(handler);
        }

        #endregion

        #region Attributes

        public bool SetAttribute(string name, object value)
        {
            if (!string.IsNullOrEmpty(name))
            {
                var nsObj = Utils.ToNativeObject(value);

                if (nsObj != null)
                {
                    return NativeBugsee.SetAttribute(name, nsObj.Handle);
                }
            }

            return false;
        }

        public object? GetAttribute(string name)
        {
            if (!string.IsNullOrEmpty(name))
            {
                IntPtr value = NativeBugsee.GetAttribute(name);

                if (value != IntPtr.Zero)
                {
                    return (new Utils.NSObjectWrapper(value)).ToObject();
                }
            }

            return null;
        }

        public bool GetAttribute<T>(string name, out T? result)
        {
            result = default(T);

            if (!string.IsNullOrEmpty(name))
            {
                IntPtr value = NativeBugsee.GetAttribute(name);

                if (value != IntPtr.Zero)
                {
                    try
                    {
                        result = (new Utils.NSObjectWrapper(value)).ToObject<T>();

                        return true;
                    }
                    catch (Exception) { }
                }
            }

            return false;
        }

        public bool ClearAllAttributes()
        {
            return NativeBugsee.ClearAllAttributes();
        }

        public bool ClearAttribute(string name)
        {
            return NativeBugsee.ClearAttribute(name);
        }

        #endregion

        #region Reporting

        public void Upload(string summary = "", string description = "", BugseeSeverityLevel? severity = null)
        {
            var targetSeverity = ((severity == null || !severity.HasValue) ? lastLaunchOptions?.DefaultBugPriority : severity.Value) ?? BugseeSeverityLevel.Low;
            NativeBugsee.UploadWithSummary(summary, description, (BugseePlugin.iOS.Bindings.BugseeSeverityLevel)targetSeverity);
        }

        public void ShowReport(string summary = "", string description = "", BugseeSeverityLevel? severity = null)
        {
            var targetSeverity = ((severity == null || !severity.HasValue) ? lastLaunchOptions?.DefaultBugPriority : severity.Value) ?? BugseeSeverityLevel.Low;
            NativeBugsee.ShowReportControllerWithSummary(summary, description, (BugseePlugin.iOS.Bindings.BugseeSeverityLevel)targetSeverity);
        }

        public void CreateReport(BugseeExtendedReportCreationHandler reportCreationHandler)
        {
            NativeBugsee.CreateReport((nativeReportPtr) =>
            {
                var nativeReportRaw = ObjCRuntime.Runtime.GetNSObject(nativeReportPtr);
                if (nativeReportRaw == null)
                    return;

                if (nativeReportRaw is not Bindings.BugseeExtendedReport nativeReport)
                    return;

                byte[]? screenshotBytes = null;

                if (nativeReport.Screenshot != null)
                {
                    try
                    {
                        screenshotBytes = nativeReport.Screenshot.AsPNG().ToArray();
                    }
                    catch (Exception)
                    {
                        // At least it can throw OOM exception
                    }
                }

                var report = new ExtendedReport
                {
                    NativeObject = nativeReport,

                    Summary = nativeReport.Summary,
                    Description = nativeReport.ReportDescription,
                    Severity = (BugseeSeverityLevel)nativeReport.Severity,
                    ScreenshotData = screenshotBytes
                };

                // report.Screenshot = nativeReport.Screenshot?.ToBitmap();
                reportCreationHandler(report);
            });
        }

        public void Upload(IBugseeExtendedReport report)
        {
            if (report is ExtendedReport extendedReport)
            {
                var nativeReport = extendedReport.ToNative();
                if (nativeReport != null)
                {
                    NativeBugsee.UploadReport(nativeReport);
                }
            }
        }

        #endregion

        #region Feedback

        public void SetNewFeedbackMessagesHandler(BugseeNewFeedbackMessagesHandler handler)
        {
            managedDelegate.SetFeedbackHandler(handler);
        }

        public void ShowFeedbackUI()
        {
            NativeBugsee.ShowFeedbackController();
        }

        public void SetFeedbackGreetingMessage(string message)
        {
            NativeBugsee.SetDefaultFeedbackGreeting(message);
        }

        #endregion

        #region Attachments

        public void SetAttachmentsHandler(BugseeAttachmentsHandler handler)
        {
            managedDelegate.SetAttachmentsHandler(handler);
        }

        #endregion

        #region Network

        private static void RegisterNetworkEventInternal(IBugseeNetworkEvent netEvent, bool isOverride)
        {
            var nativeNetEvent = Utils.ToNativeNetworkEvent(netEvent);
            if (nativeNetEvent != null)
            {
                NativeBugsee.RegisterNetworkEvent(nativeNetEvent, false);
            }
        }

        public void SetNetworkEventFilter(BugseeNetworkEventFilterHandler handler)
        {
            networkHandler = handler;

            BugseeNetworkEventLogger.SetNetworkFilterHandler(handler);

            if (handler != null)
            {
                NativeBugsee.SetNetworkEventFilter(NetworkEventFilterMethod);
            }
            else
            {
                NativeBugsee.RemoveNetworkEventFilter();
            }
        }

        private void NetworkEventFilterMethod(IntPtr netEventPtr, Bindings.BugseeNetworkFilterDecisionBlock decisionBlock)
        {
            var netEventRaw = ObjCRuntime.Runtime.GetNSObject(netEventPtr);
            if (netEventRaw == null)
                return;

            var netEvent = netEventRaw as Bindings.BugseeNetworkEvent;
            if (netEvent == null)
                return;

            if (networkHandler != null)
            {
                try
                {
                    networkHandler.Invoke(
                        Utils.FromNativeNetworkEvent(netEvent),
                        delegate (IBugseeNetworkEvent resultNetworkEvent)
                        {
                            if (resultNetworkEvent == null)
                            {
                                // User decided not to pass any value
                                decisionBlock(IntPtr.Zero);
                            }
                            else
                            {
                                // Passing event as is crashes app instantly. So,
                                // we send copy here
                                decisionBlock(netEventPtr);
                            }
                        }
                    );
                }
                catch (Exception e)
                {
                    global::BugseePlugin.Bugsee.Log($"Bugsee: Network callback execution failed: {e.Message}", BugseeLogLevel.Error);

                    // User code failed to handle event. Ignore it completely.
                    decisionBlock(IntPtr.Zero);
                }
            }
            else
            {
                decisionBlock(netEventPtr);
            }
        }

        #endregion

        #region Lifecycle

        public void SetLifecycleEventHandler(BugseeLifecycleEventHandler handler)
        {
            managedDelegate.SetLifecycleEventHandler(handler);
        }

        #endregion

        #region Information

        public string? Email
        {
            get => NativeBugsee.GetEmail();
            set => NativeBugsee.SetEmail(value ?? "");
        }

        #endregion

        #region View hierarchy

        public void CaptureViewHierarchy()
        {
            NativeBugsee.CaptureViewHierarchy();
        }

        #endregion

        #region Internal declarations

        private class BugseeManagedDelegate : NSObject
        {
            private BugseeAttachmentsHandler? userHandler = null;
            private BugseeNewFeedbackMessagesHandler? feedbackHandler = null;
            private BugseeLogEventFilterHandler? logHandler = null;
            private BugseeLifecycleEventHandler? lifecycleHandler = null;


            private void NotifyFeedbackMessages(IntPtr messagesPtr)
            {
                if (feedbackHandler != null && messagesPtr != IntPtr.Zero)
                {
                    var stringMessages = CFArray.StringArrayFromHandle(messagesPtr);
                    var validMessages = stringMessages
                        ?.Where(m => m != null)
                        .Select(m => m!)
                        ?.ToArray();

                    if (validMessages != null)
                    {
                        try
                        {
                            feedbackHandler(validMessages);
                        }
                        catch (Exception e)
                        {
                            BugseePlugin.Bugsee.Log($"[BUGSEE]: Exception in user code: {e.Message}");
                            BugseePlugin.Bugsee.Log($"[BUGSEE]: Exception.StackTrace:\n {e.StackTrace}");
                        }
                    }
                }
            }

            [Export("bugseeAttachmentsForReport:")]
            public IntPtr BugseeAttachmentsForReport(IntPtr reportPtr)
            {
                var resultArray = new NSMutableArray<Bindings.BugseeAttachment>();

                if (userHandler != null)
                {
                    IList<IBugseeAttachment>? managedAttachments = null;

                    try
                    {
                        managedAttachments = userHandler.Invoke(Report.FromNative(reportPtr));
                    }
                    catch (Exception) { }

                    if (managedAttachments != null)
                    {
                        var nativeAttachments = new List<Bindings.BugseeAttachment>();

                        foreach (BugseePlugin.BugseeAttachment managedAttachment in managedAttachments)
                        {
                            var nativeAttachment = new Bindings.BugseeAttachment();

                            NSData? attachmentData = null;

                            if (managedAttachment.DataBytes != null)
                            {
                                attachmentData = NSData.FromArray(managedAttachment.DataBytes);
                            }
                            else if (!string.IsNullOrEmpty(managedAttachment.DataPath))
                            {
                                attachmentData = NSData.FromFile(managedAttachment.DataPath);
                                nativeAttachment.Filename = managedAttachment.DataPath;
                            }
                            else if (!string.IsNullOrEmpty(managedAttachment.DataString))
                            {
                                attachmentData = NSData.FromString(managedAttachment.DataString);
                            }

                            if (attachmentData != null)
                            {
                                nativeAttachment.Name = managedAttachment.Name;
                                nativeAttachment.Data = attachmentData;

                                if (!string.IsNullOrEmpty(managedAttachment.FileName))
                                {
                                    nativeAttachment.Filename = managedAttachment.FileName;
                                }

                                nativeAttachments.Add(nativeAttachment);
                            }
                        }

                        resultArray.AddObjects(nativeAttachments.ToArray());
                    }
                }

                return resultArray.Handle;
            }


            [Export("bugsee:didReceiveFeedbackResponse:")]
            public void BugseeNewFeedbackResponse(IntPtr bugseePtr, IntPtr messagesPtr)
            {
                NotifyFeedbackMessages(messagesPtr);
            }

            [Export("bugsee:didReceiveNewFeedback:")]
            public void BugseeNewFeedbackMessages(IntPtr bugseePtr, IntPtr messagesPtr)
            {
                NotifyFeedbackMessages(messagesPtr);
            }

            // @optional -(void)bugseeFilterLog:(BugseeLogEvent * _Nonnull)log completionHandler:(BugseeLogFilterDecisionBlock _Nonnull)decisionBlock;
            [Export("bugseeFilterLog:completionHandler:")]
            public void BugseeFilterLogEvent(Bindings.BugseeLogEvent @event, IntPtr decisionBlock)
            {
                if (logHandler == null)
                {
                    // User handler is not provided, so
                    // log everything

                    Bindings.BugseeDecisionBlockProxy.InvokeWithLogEvent(decisionBlock, @event.Handle);
                    return;
                }

                IBugseeLogEvent logEvent = new Log.ManagedBugseeLogEvent()
                {
                    Message = @event.Text,
                    Level = (BugseeLogLevel)(ulong)@event.Level
                };

                try
                {
                    logHandler(logEvent, (filteredLogEvent) =>
                    {
                        if (filteredLogEvent != null)
                        {
                            @event.Text = filteredLogEvent.Message;
                            @event.Level = (Bindings.BugseeLogLevel)(ulong)filteredLogEvent.Level;

                            Bindings.BugseeDecisionBlockProxy.InvokeWithLogEvent(decisionBlock, @event.Handle);
                            return;
                        }
                    });
                }
                catch (Exception)
                {
                    // Do not log anything on error
                }

                Bindings.BugseeDecisionBlockProxy.InvokeWithLogEvent(decisionBlock, IntPtr.Zero);
            }

            [Export("bugseeLifecycleEvent:")]
            public void OnLifecycleEvent(BugseeLifecycleEventType eventType)
            {
                lifecycleHandler?.Invoke(eventType);
            }

            public void SetAttachmentsHandler(BugseeAttachmentsHandler handler)
            {
                userHandler = handler;
            }

            public void SetFeedbackHandler(BugseeNewFeedbackMessagesHandler handler)
            {
                feedbackHandler = handler;
            }

            public void SetLogHandler(BugseeLogEventFilterHandler handler)
            {
                logHandler = handler;
            }

            public void SetLifecycleEventHandler(BugseeLifecycleEventHandler handler)
            {
                lifecycleHandler = handler;
            }
        }

        #endregion
    }
}
