using System;
using BugseePlugin.Bindings.iOS.Feedback;
using BugseePlugin.Internal.Facade.Feedback;

namespace BugseePlugin
{
    public static partial class BugseeFeedback
    {
        static partial void CreatePlatformNative(ref IFeedbackNative? native) => native = new BugseePlugin.Platforms.Ios.IosFeedbackNative();
    }
}

namespace BugseePlugin.Platforms.Ios
{
    /// <summary>
    /// THIN: <c>BGSNetFeedback</c> of the Swift add-on glue. <c>EnsureRegistered</c> runs here, at registration, which must be before the SDK
    /// launches. The glue holds the listener (the add-on holds it weakly) and calls back on the main queue; show and the greeting hop to main inside the glue.
    /// </summary>
    internal sealed class IosFeedbackNative : IFeedbackNative
    {
        public IosFeedbackNative()
        {
            BGSNetFeedbackBridge.EnsureRegistered();
        }

        public bool IsAvailable() => BGSNetFeedbackBridge.IsAvailable();

        public void Show() => BGSNetFeedbackBridge.Show();

        public void SetGreeting(string? greeting) => BGSNetFeedbackBridge.SetGreeting(greeting);

        public void SetHandlers(Action<string[]>? received, Action<string>? sent)
        {
            if (received == null && sent == null)
            {
                BGSNetFeedbackBridge.SetHandlers(null, null);
                return;
            }
            BGSNetFeedbackBridge.SetHandlers(
                texts => received?.Invoke(texts),
                text => sent?.Invoke(text));
        }
    }
}
