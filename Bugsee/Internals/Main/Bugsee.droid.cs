using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Android.App;
using NativeBugsee = Com.Bugsee.Library.Bugsee;
using NativeLogs = Com.Bugsee.Library.Logs;
using NativeEvents = Com.Bugsee.Library.Events;
using NativeAttachments = Com.Bugsee.Library.Attachment;
using NativeLifecycle = Com.Bugsee.Library.Lifecycle;
using NativeNetwork = Com.Bugsee.Library.Network;
using Com.Bugsee.Library.Network;
using System.IO;

namespace BugseePlugin.Internals
{
    internal partial class Bugsee
    {
        private InternalAttachmentsProvider? attachmentsProvider;
        private BugseeNetworkEventFilterHandler? networkHandler = null;


        private void InitPlatform()
        {
            attachmentsProvider = new InternalAttachmentsProvider();
            NativeBugsee.SetReportAttachmentsProvider(attachmentsProvider);
            NativeBugsee.SetExceptionSerializerCallback(SerializeException);
            Net.BugseeNetworkEventLogger.SetNetworkEventRegistrationHandler(RegisterNetworkEventInternal);
        }


        public bool HandleTaskExceptions
        {
            get => NativeBugsee.HandleTaskExceptions;
            set => NativeBugsee.HandleTaskExceptions = value;
        }

        public void Assert(bool condition, string description = "", string location = "")
        {
            // NOOP
        }

        #region Manipulation

        public void Launch(BugseeLaunchContextProviderHandler contextProvider, string appToken, IBugseeLaunchOptions? options = null)
        {
            var context = contextProvider?.Invoke();
            if (context == null)
            {
                Launch(appToken, options);
            }

            if (context is Activity startActivity)
            {
                var serializedOptions = InitAndTransformOptionsInternal(options, AndroidLaunchOptions.GetDefaultOptions());

                NativeBugsee.Launch(startActivity, appToken, Utils.ToJavaObjectsDictinary(serializedOptions));

                if (lastLaunchOptions?.CrashReport != false)
                {
                    NativeBugsee.AttachExceptionHandlers();
                }
                else
                {
                    NativeBugsee.DetachExceptionHandlers();
                }
            }
            else
            {
                Launch(appToken, options);
            }
        }


        public void Launch(string appToken, IBugseeLaunchOptions? options = null)
        {
            var serializedOptions = InitAndTransformOptionsInternal(options, AndroidLaunchOptions.GetDefaultOptions());
            var app = (global::Android.App.Application)Application.Context;
            NativeBugsee.Launch(app, appToken, Utils.ToJavaObjectsDictinary(serializedOptions));

            if (lastLaunchOptions?.CrashReport != false)
            {
                NativeBugsee.AttachExceptionHandlers();
            }
            else
            {
                NativeBugsee.DetachExceptionHandlers();
            }
        }

        public Task Stop()
        {
            NativeBugsee.DetachExceptionHandlers();
            NativeBugsee.Stop();

            return Task.FromResult<bool>(true);
        }

        public void Relaunch(IBugseeLaunchOptions options)
        {
            var serializedOptions = InitAndTransformOptionsInternal(options ?? lastLaunchOptions, AndroidLaunchOptions.GetDefaultOptions());
            NativeBugsee.Relaunch(Utils.ToJavaObjectsDictinary(serializedOptions));
        }

        public Task<bool> DeleteCollectedDataOnDevice()
        {
            var t = new TaskCompletionSource<bool>();
            NativeBugsee.DeleteCollectedDataOnDevice(new InternalDataDeletionListener((success) =>
            {
                t.SetResult(success);
            }));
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
                NativeBugsee.AddSecureRectangle(Utils.ToNativeAndroidRect(rect));
            }
        }

        public IBugseeSecureRect[] GetAllSecureRects()
        {
            var androidRects = NativeBugsee.AllSecureRectangles;

            if ((androidRects != null) && androidRects.Any())
            {
                return androidRects.Select(
                    rect => new BugseeSecureRect(
                        rect.Left,
                        rect.Top,
                        rect.Right - rect.Left,
                        rect.Bottom - rect.Top
                    )
                ).ToArray();
            }

            return Array.Empty<BugseeSecureRect>();
        }

        public void RemoveAllSecureRects()
        {
            NativeBugsee.RemoveAllSecureRectangles();
        }

        public void RemoveSecureRect(IBugseeSecureRect rect)
        {
            NativeBugsee.RemoveSecureRectangle(Utils.ToNativeAndroidRect(rect));
        }

        public void SetKeyboardVisibility(bool isVisible)
        {
            // NOOP
        }

        #endregion

        #region Events, Traces & Logging

        public void Event(string name, IDictionary<string, object>? parameters = null)
        {
            if (parameters == null)
            {
                NativeBugsee.Event(name);
            }
            else
            {
                NativeBugsee.Event(name, Utils.ToJavaObjectsDictinary(parameters));
            }
        }

        public void Trace(string name, object value)
        {
            var jObj = Utils.ToJavaObject(value);
            if (jObj != null)
            {
                NativeBugsee.Trace(name, jObj);
            }
        }

        public void Log(string message, BugseeLogLevel level = BugseeLogLevel.Debug)
        {
            NativeBugsee.Log(message, Utils.ToNativeLogLevel(level));
        }

        public void SetLogFilter(BugseeLogEventFilterHandler handler)
        {
            NativeBugsee.SetLogFilter(handler != null ? new InternalLogFilter(handler) : null);
        }

        public void LogException(Exception e)
        {
            if (e != null)
            {
                // TODO: Unify exception handling and logging
                var xme = new Com.Bugsee.Library.DotnetManagedException(e, SerializeException(e));
                NativeBugsee.LogException(Java.Lang.Throwable.FromException(xme));
            }
        }


        #endregion

        #region Attributes

        public bool SetAttribute(string name, object value)
        {
            if (!string.IsNullOrEmpty(name))
            {
                NativeBugsee.SetAttribute(name, Utils.ToJavaObject(value));
                return true;
            }

            return false;
        }

        public bool ClearAllAttributes()
        {
            NativeBugsee.ClearAllAttributes();
            return true;
        }

        public bool ClearAttribute(string name)
        {
            if (!string.IsNullOrEmpty(name))
            {
                NativeBugsee.ClearAttribute(name);
                return true;
            }

            return false;
        }

        public object? GetAttribute(string name)
        {
            if (!string.IsNullOrEmpty(name))
            {
                return NativeBugsee.GetAttribute(name);
            }

            return null;
        }

        public bool GetAttribute<T>(string name, out T? result)
        {
            result = default(T);

            if (!string.IsNullOrEmpty(name))
            {
                try
                {
                    result = Utils.FromJavaObject<T>(NativeBugsee.GetAttribute(name));
                }
                catch (Exception)
                {
                    return false;
                }

                return true;
            }

            return false;
        }

        #endregion

        #region Reporting

        public void ShowReport(string summary = "", string description = "", BugseeSeverityLevel? severity = null)
        {
            var targetSeverity = ((severity == null || !severity.HasValue) ? lastLaunchOptions?.DefaultBugPriority : severity.Value) ?? BugseeSeverityLevel.Low;
            NativeBugsee.ShowReportDialog(summary, description, (severity == null) ? null : Utils.ToNativeSeverity(targetSeverity));
        }

        public void Upload(string summary = "", string description = "", BugseeSeverityLevel? severity = null)
        {
            var targetSeverity = ((severity == null || !severity.HasValue) ? lastLaunchOptions?.DefaultBugPriority : severity.Value) ?? BugseeSeverityLevel.Low;
            NativeBugsee.Upload(summary, description, Utils.ToNativeSeverity(targetSeverity));
        }

        public void CreateReport(BugseeExtendedReportCreationHandler reportCreationHandler)
        {
            NativeBugsee.CreateReport(new InternalCreateReportListener(reportCreationHandler));
        }

        public void Upload(IBugseeExtendedReport report)
        {
            if (report is ExtendedReport extendedReport) {
                var nativeReport = extendedReport.ToNative();
                if (nativeReport != null) {
                    NativeBugsee.Upload(nativeReport);
                }
            }
        }

        #endregion

        #region Feedback

        public void SetFeedbackGreetingMessage(string message)
        {
            NativeBugsee.SetDefaultFeedbackGreeting(message);
        }

        public void SetNewFeedbackMessagesHandler(BugseeNewFeedbackMessagesHandler handler)
        {
            NativeBugsee.SetOnNewFeedbackListener(handler != null ? new InternalFeedbackListener(handler) : null);
        }

        public void ShowFeedbackUI()
        {
            NativeBugsee.ShowFeedbackActivity(null);
        }

        #endregion

        #region Attachments

        public void SetAttachmentsHandler(BugseeAttachmentsHandler handler)
        {
            this.attachmentsProvider?.SetAttachmentsHandler(handler);
        }

        #endregion

        #region Network

        private void RegisterNetworkEventInternal(IBugseeNetworkEvent netEvent, bool isOverride)
        {
            var nativeNetEvent = Utils.ToNativeNetworkEvent(netEvent);
            // set flags below explicitly
            nativeNetEvent.IsFiltered = true;
            nativeNetEvent.IsSupplement = isOverride;
            Com.Bugsee.Library.BugseeInternalAdapter.AddNetworkEvent(nativeNetEvent);
        }

        public void SetNetworkEventFilter(BugseeNetworkEventFilterHandler handler)
        {
            networkHandler = handler;
            Net.BugseeNetworkEventLogger.SetNetworkFilterHandler(handler);
            NativeBugsee.SetNetworkEventFilter(handler != null ? new InternalNetworkFilter(handler) : null);
        }

        #endregion

        #region Lifecycle

        public void SetLifecycleEventHandler(BugseeLifecycleEventHandler handler)
        {
            NativeBugsee.SetLifecycleEventsListener(handler != null ? new InternalLifecycleListener(handler) : null);
        }

        #endregion

        #region Information

        public string? Email
        {
            get => NativeBugsee.Email;
            set => NativeBugsee.Email = value;
        }

        #endregion

        #region View hierarchy

        public void CaptureViewHierarchy()
        {
            NativeBugsee.CaptureViewHierarchy();
        }

        #endregion

        #region Internal declarations

        private sealed class InternalCreateReportListener : Java.Lang.Object, Com.Bugsee.Library.Bugsee.IExtendedReportCreatedListener
        {
            private readonly BugseeExtendedReportCreationHandler reportHandler;

            public InternalCreateReportListener(BugseeExtendedReportCreationHandler handler)
            {
                reportHandler = handler;
            }

            public void OnCreated(NativeAttachments.ExtendedReport? report)
            {
                ExtendedReport? extendedReport = null;

                if (report != null)
                {
                    byte[]? screenshotBytes = null;
                    
                    if (report.Screenshot != null) {
                        try {
                            using var ms = new MemoryStream();
                            report.Screenshot.Compress(Android.Graphics.Bitmap.CompressFormat.Png, 100, ms);
                            screenshotBytes = ms.ToArray();
                        } catch (Exception) {
                            // At least, this may throw OOM exception
                        }
                    }

                    extendedReport = new ExtendedReport
                    {
                        NativeObject = report,
                        Summary = report.Summary,
                        Description = report.Description,
                        ScreenshotData = screenshotBytes,
                        Severity = Utils.FromNativeSeverity(report?.Severity)
                    };
                }

                reportHandler(extendedReport);
            }
        }

        private sealed class InternalLogFilter : Java.Lang.Object, NativeLogs.ILogFilter
        {
            private BugseeLogEventFilterHandler logHandler;


            internal InternalLogFilter(BugseeLogEventFilterHandler handler)
            {
                logHandler = handler;
            }

            public void Filter(NativeLogs.IBugseeLog? p0, NativeLogs.ILogListener? p1)
            {
                IBugseeLogEvent logEvent = new Log.ManagedBugseeLogEvent()
                {
                    Message = p0?.Message ?? "",
                    Level = (BugseeLogLevel)(ulong)(p0?.Level?.IntValue ?? 3)    // Fallback to Info
                };

                try
                {
                    logHandler(logEvent, (IBugseeLogEvent userLogEvent) =>
                    {
                        if (userLogEvent != null)
                        {
                            if (p0 != null)
                            {
                                p0.Message = userLogEvent.Message;
                                p0.Level = NativeEvents.BugseeLogLevel.FromIntValue((int)userLogEvent.Level);
                            }

                            p1?.OnLog(p0);
                        }
                    });
                }
                catch (Exception)
                {
                    // Do not log anything on error
                }
            }
        }

        private sealed class InternalFeedbackListener : Java.Lang.Object, Com.Bugsee.Library.Feedback.IOnNewFeedbackListener
        {
            private BugseeNewFeedbackMessagesHandler? feedbackHandler = null;

            public InternalFeedbackListener(BugseeNewFeedbackMessagesHandler handler)
            {
                this.feedbackHandler = handler;
            }

            public void OnNewFeedback(IList<string>? messages)
            {
                if (this.feedbackHandler != null)
                {
                    try
                    {
                        string[]? arrMessages = null;

                        if (messages != null)
                        {
                            arrMessages = new string[messages.Count];
                            messages.CopyTo(arrMessages, 0);
                        }
                        else
                        {
                            arrMessages = new string[] { };
                        }

                        this.feedbackHandler(arrMessages);
                    }
                    catch (Exception) { }
                }
            }
        }

        private sealed class InternalAttachmentsProvider : Java.Lang.Object, NativeAttachments.IReportAttachmentsProvider
        {
            private BugseeAttachmentsHandler? userHandler = null;

            public void SetAttachmentsHandler(BugseeAttachmentsHandler handler)
            {
                this.userHandler = handler;
            }

            public IList<NativeAttachments.CustomAttachment> GetAttachments(NativeAttachments.Report? report)
            {
                if (this.userHandler != null && report != null)
                {
                    return ToNativeAttachments(userHandler.Invoke(Report.FromNative(report)));
                }

                return new List<NativeAttachments.CustomAttachment>();
            }

            private IList<NativeAttachments.CustomAttachment> ToNativeAttachments(IList<IBugseeAttachment> managedAttachments)
            {
                if (managedAttachments != null)
                {
                    var nativeAttachments = new List<NativeAttachments.CustomAttachment>();

                    foreach (BugseeAttachment managedAttachment in managedAttachments)
                    {
                        var nativeAttachment = Utils.ToNativeAttachment(managedAttachment);
                        if (nativeAttachment != null)
                        {
                            nativeAttachments.Add(nativeAttachment);
                        }
                    }

                    return nativeAttachments;
                }

                return new System.Collections.Generic.List<NativeAttachments.CustomAttachment>();
            }
        }

        private sealed class InternalLifecycleListener : Java.Lang.Object, NativeLifecycle.ILifecycleEventListener
        {
            private readonly BugseeLifecycleEventHandler? userHandler = null;

            internal InternalLifecycleListener(BugseeLifecycleEventHandler handler)
            {
                userHandler = handler;
            }

            public void OnEvent(NativeLifecycle.LifecycleEventTypes? p0)
            {
                if (p0 != null)
                {
                    try
                    {
                        userHandler?.Invoke((BugseeLifecycleEventType)p0.IntValue);
                    }
                    catch (Exception)
                    {
                        // ?
                    }
                }
            }
        }

        private sealed class InternalNetworkFilter : Java.Lang.Object, NativeNetwork.INetworkEventFilter
        {
            private BugseeNetworkEventFilterHandler? userHandler = null;

            internal InternalNetworkFilter(BugseeNetworkEventFilterHandler handler)
            {
                userHandler = handler;
            }

            public void Filter(NativeNetwork.Data.IBugseeNetworkEvent? netEvent, INetworkEventListener? listener)
            {
                if (netEvent != null && userHandler != null && listener != null)
                {
                    try
                    {
                        var managedEvent = Utils.FromNativeNetworkEvent(netEvent);
                        userHandler.Invoke(managedEvent, (IBugseeNetworkEvent filteredEvent) =>
                        {
                            if (filteredEvent != null)
                            {
                                netEvent.Url = filteredEvent.Url;
                                netEvent.Headers = Utils.ToJavaObjectsDictinary(filteredEvent.Headers);
                                netEvent.Body = filteredEvent.Body?.ToString() ?? "";
                                netEvent.ErrorShortMessage = filteredEvent.ShortError;
                                listener.OnEvent(netEvent);
                            }
                        });
                        return;
                    }
                    catch (Exception)
                    {
                        // Do not register event in case of filtration error
                        return;
                    }
                }

                listener?.OnEvent(netEvent);
            }
        }

        private sealed class InternalDataDeletionListener : Java.Lang.Object, Com.Bugsee.Library.Data.ICollectedDataDeletionEventListener
        {
            private CollectedDataDeletionEventHandler userHandler;

            internal InternalDataDeletionListener(CollectedDataDeletionEventHandler handler)
            {
                userHandler = handler;
            }

            public void OnDataDeleted(bool p0)
            {
                userHandler?.Invoke(p0);
            }

            #endregion
        }
    }
}
