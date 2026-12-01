using System;
using BugseePlugin.Internal.Facade.Core;

namespace BugseePlugin
{
    public static partial class Bugsee
    {
        /// <summary>
        /// Presents the in-app feedback chat. It needs the <c>Bugsee.Feedback</c> package; without it nothing is shown and one debug
        /// warning says so.
        /// </summary>
        /// <remarks>Without a native SDK: does nothing (one debug warning per process). Never throws.</remarks>
        public static void ShowFeedbackUI() => Guard.Run(() =>
        {
            var runtime = FacadeRuntime.Current;
            if (!runtime.IsSupported)
            {
                runtime.NoteDropped(nameof(ShowFeedbackUI));
                return;
            }
            if (!runtime.Feedback.Show())
            {
                FacadeDiagnostics.WarnOnce(
                    "feedback-package-missing",
                    nameof(ShowFeedbackUI) + ": the Bugsee.Feedback package is not installed or has not registered, so nothing was shown. "
                    + "Add the package; if your app never touches its types otherwise, call BugseeFeedback.Register().");
            }
        });

        /// <summary>Replaces the greeting shown at the top of an empty feedback conversation. Null restores the default.</summary>
        /// <param name="message">The greeting, or null.</param>
        /// <remarks>Kept and applied when the feedback package registers, if that happens later. Without a native SDK: kept, never shown. Never throws.</remarks>
        public static void SetFeedbackGreetingMessage(string? message) => Guard.Run(() =>
        {
            var runtime = FacadeRuntime.Current;
            runtime.Feedback.SetGreeting(message);
            runtime.NoteDropped(nameof(SetFeedbackGreetingMessage));
        });

        /// <summary>
        /// Registers the handler called when new messages from the Bugsee team arrive in the feedback chat. Null removes it.
        /// (The old SDK named this delegate <c>BugseeNewFeedbackMessagesHandler</c>; the lambda or method you pass converts unchanged.)
        /// </summary>
        /// <param name="handler">Receives the new messages' text, oldest first, never null or empty. Called on a thread the SDK chooses,
        /// never from inside a Bugsee call of yours; if it throws, the exception is contained and one debug warning (class name only) is written.</param>
        /// <remarks>Kept and applied when the feedback package registers, if that happens later. Without a native SDK: kept, never invoked. Never throws.</remarks>
        public static void SetNewFeedbackMessagesHandler(Action<string[]>? handler) => Guard.Run(() =>
        {
            var runtime = FacadeRuntime.Current;
            runtime.Feedback.SetHandler(handler);
            runtime.NoteDropped(nameof(SetNewFeedbackMessagesHandler));
        });
    }
}
