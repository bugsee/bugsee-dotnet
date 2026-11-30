namespace BugseePlugin
{
    public static partial class Bugsee
    {
        /// <summary>
        /// Presents the in-app feedback chat. It needs the <c>Bugsee.Feedback</c> package; without it nothing is shown and one debug
        /// warning says so.
        /// </summary>
        /// <remarks>Without a native SDK: does nothing (one debug warning per process). Never throws.</remarks>
        public static void ShowFeedbackUI()
        {
        }

        /// <summary>Replaces the greeting shown at the top of an empty feedback conversation. Null restores the default.</summary>
        /// <param name="message">The greeting, or null.</param>
        /// <remarks>Kept and applied when the feedback package registers, if that happens later. Without a native SDK: kept, never shown. Never throws.</remarks>
        public static void SetFeedbackGreetingMessage(string? message)
        {
        }

        /// <summary>Registers the handler called when new messages arrive in the feedback chat. Null removes it.</summary>
        /// <param name="handler">The handler, or null.</param>
        /// <remarks>Kept and applied when the feedback package registers, if that happens later. Without a native SDK: kept, never invoked. Never throws.</remarks>
        public static void SetNewFeedbackMessagesHandler(BugseeNewFeedbackMessagesHandler? handler)
        {
        }
    }
}
