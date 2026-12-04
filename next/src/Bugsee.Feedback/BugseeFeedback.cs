using System;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Facade.Feedback;

namespace BugseePlugin
{
    /// <summary>
    /// Entry point of the optional <c>Bugsee.Feedback</c> package: it connects the platform feedback add-on to <see cref="Bugsee.ShowFeedbackUI"/>,
    /// <see cref="Bugsee.SetFeedbackGreetingMessage(string?)"/> and <see cref="Bugsee.SetNewFeedbackMessagesHandler(Action{string[]}?)"/>.
    /// </summary>
    public static partial class BugseeFeedback
    {
        private static readonly object Gate = new object();
        private static FeedbackHub? s_hub;
        private static FeedbackRegistrar? s_registrar;

        /// <summary>
        /// Raised when the user sends a feedback message (the text of that message). Subscribers that throw are ignored.
        /// </summary>
        /// <remarks>Without a native SDK: never raised.</remarks>
        public static event Action<string>? MessageSent
        {
            add
            {
                if (value != null)
                {
                    Guard.Run(() => FacadeRuntime.Current.Feedback.MessageSent += value, nameof(MessageSent));
                }
            }
            remove
            {
                if (value != null)
                {
                    Guard.Run(() => FacadeRuntime.Current.Feedback.MessageSent -= value, nameof(MessageSent));
                }
            }
        }

        /// <summary>
        /// Connects the feedback add-on. Call it once, before <c>Bugsee.LaunchAsync</c> (on iOS the add-on must be registered before the SDK launches).
        /// Calling it again does nothing. A greeting or a handler that was set earlier is applied now.
        /// </summary>
        /// <returns><c>true</c> when the add-on is connected (now or before); <c>false</c> when this platform has none.</returns>
        /// <remarks>Without a native SDK: returns <c>false</c> and does nothing.</remarks>
        public static bool Register() => Guard.Run(() =>
        {
            FeedbackRegistrar registrar;
            lock (Gate)
            {
                var hub = FacadeRuntime.Current.Feedback;
                if (s_registrar == null || !ReferenceEquals(s_hub, hub))
                {
                    s_hub = hub;
                    s_registrar = new FeedbackRegistrar(hub, CreateNative, WhenLaunched);
                }
                registrar = s_registrar;
            }
            return registrar.Register();
        }, false, nameof(Register));

        // The registrar asks to be told when the SDK reaches Launched (the extension may only exist from then on).
        private static void WhenLaunched(Action retry) =>
            FacadeRuntime.Current.LifecycleController.AddStatusChanged((_, e) =>
            {
                if (e.Status == BugseeStatus.Launched)
                {
                    retry();
                }
            });

        private static IFeedbackNative? CreateNative()
        {
            IFeedbackNative? native = null;
            CreatePlatformNative(ref native); // implemented on Android and iOS only
            return native;
        }

        static partial void CreatePlatformNative(ref IFeedbackNative? native);
    }
}
