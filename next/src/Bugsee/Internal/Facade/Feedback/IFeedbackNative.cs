using System;

namespace BugseePlugin.Internal.Facade.Feedback
{
    /// <summary>What the feedback add-on needs from the platform glue, in managed types (Android <c>FeedbackAccess</c>, iOS <c>BGSNetFeedback</c>).</summary>
    internal interface IFeedbackNative
    {
        /// <summary>Whether the native add-on is there (Android <c>FeedbackAccess.IsAvailable()</c>, iOS <c>BGSNetFeedbackBridge.IsAvailable()</c>).</summary>
        bool IsAvailable();

        void Show();

        void SetGreeting(string? greeting);

        /// <summary>Both null removes the native listener.</summary>
        void SetHandlers(Action<string[]>? received, Action<string>? sent);
    }
}
