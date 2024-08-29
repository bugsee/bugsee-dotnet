using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace BugseePlugin.Internals
{
    internal partial class Bugsee
    {
        private void InitPlatform()
        {

        }

        public string? Email { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }

        public bool HandleTaskExceptions { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }

        public void AddSecureRect(IBugseeSecureRect rect)
        {
            throw new NotImplementedException();
        }

        public void Assert(bool condition, string description = "", string location = "")
        {
            throw new NotImplementedException();
        }

        public bool ClearAllAttributes()
        {
            throw new NotImplementedException();
        }

        public bool ClearAttribute(string name)
        {
            throw new NotImplementedException();
        }

        public void Event(string name, IDictionary<string, object>? parameters = null)
        {
            throw new NotImplementedException();
        }

        public IBugseeSecureRect[] GetAllSecureRects()
        {
            throw new NotImplementedException();
        }

        public object? GetAttribute(string name)
        {
            throw new NotImplementedException();
        }

        public bool GetAttribute<T>(string name, out T? result)
        {
            throw new NotImplementedException();
        }

        public void Launch(BugseeLaunchContextProviderHandler contextProvider, string appToken, IBugseeLaunchOptions? options = null)
        {
            throw new NotImplementedException();
        }

        public void Launch(string appToken, IBugseeLaunchOptions? options = null)
        {
            throw new NotImplementedException();
        }

        public void Log(string message, BugseeLogLevel level = BugseeLogLevel.Debug)
        {
            throw new NotImplementedException();
        }

        public void LogException(Exception e)
        {
            throw new NotImplementedException();
        }

        public void Pause()
        {
            throw new NotImplementedException();
        }

        public void Relaunch(IBugseeLaunchOptions options)
        {
            throw new NotImplementedException();
        }

        public void RemoveAllSecureRects()
        {
            throw new NotImplementedException();
        }

        public void RemoveSecureRect(IBugseeSecureRect rect)
        {
            throw new NotImplementedException();
        }

        public void Resume()
        {
            throw new NotImplementedException();
        }

        public void SetAttachmentsHandler(BugseeAttachmentsHandler handler)
        {
            throw new NotImplementedException();
        }

        public bool SetAttribute(string name, object value)
        {
            throw new NotImplementedException();
        }

        public void SetFeedbackGreetingMessage(string message)
        {
            throw new NotImplementedException();
        }

        public void SetKeyboardVisibility(bool isVisible)
        {
            throw new NotImplementedException();
        }

        public void SetLifecycleEventHandler(BugseeLifecycleEventHandler handler)
        {
            throw new NotImplementedException();
        }

        public void SetLogFilter(BugseeLogEventFilterHandler handler)
        {
            throw new NotImplementedException();
        }

        public void SetNetworkEventFilter(BugseeNetworkEventFilterHandler handler)
        {
            throw new NotImplementedException();
        }

        public void SetNewFeedbackMessagesHandler(BugseeNewFeedbackMessagesHandler handler)
        {
            throw new NotImplementedException();
        }

        public void ShowFeedbackUI()
        {
            throw new NotImplementedException();
        }

        public void ShowReport(string summary = "", string description = "", BugseeSeverityLevel? severity = null)
        {
            throw new NotImplementedException();
        }

        public Task Stop()
        {
            throw new NotImplementedException();
        }

        public Task<bool> DeleteCollectedDataOnDevice()
        {
            throw new NotImplementedException();
        }

        public void Trace(string name, object value)
        {
            throw new NotImplementedException();
        }

        public void Upload(string summary, string description = "", BugseeSeverityLevel? severity = null)
        {
            throw new NotImplementedException();
        }

        public void CreateReport(BugseeExtendedReportCreationHandler reportCreationHandler)
        {
            throw new NotImplementedException();
        }

        public void Upload(IBugseeExtendedReport report)
        {
            throw new NotImplementedException();
        }

        public void CaptureViewHierarchy()
        {
            throw new NotImplementedException();
        }
    }
}
