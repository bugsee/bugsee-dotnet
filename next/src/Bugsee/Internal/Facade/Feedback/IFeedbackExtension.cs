using System.Collections.Generic;

namespace BugseePlugin.Internal.Facade.Feedback
{
    /// <summary>
    /// The seam of the feedback area: what the separate package <c>Bugsee.Feedback</c> registers (from a module initializer, or
    /// <c>BugseeFeedback.Register()</c>) once it can reach the native feedback extension. Android: <c>Bugsee.ext(Feedback.class)</c>
    /// with <c>showFeedbackActivity</c>, <c>setDefaultFeedbackGreeting</c>, <c>setOnNewFeedbackListener</c>. iOS: the
    /// <c>BugseeFeedback</c> package registered BEFORE launch (<c>showFeedbackUI</c>, <c>setGreeting:</c>, <c>setListener:</c>).
    /// </summary>
    internal interface IFeedbackExtension
    {
        /// <summary>Presents the feedback chat.</summary>
        void Show();

        /// <summary>Sets (null clears) the greeting of an empty conversation.</summary>
        void SetGreeting(string? greeting);

        /// <summary>Installs (null removes) the one native listener; the hub is the only listener the extension ever gets.</summary>
        void SetListener(IFeedbackListener? listener);
    }

    /// <summary>What the native feedback listener reports. May be called on any thread.</summary>
    internal interface IFeedbackListener
    {
        void OnMessagesReceived(IReadOnlyList<string?>? messages);

        void OnMessageSent(string? message);
    }
}
