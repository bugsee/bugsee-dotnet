using System;
using BugseePlugin.Internal.Facade.Feedback;
using Com.Bugsee.Dotnet.Feedback;
using NativeFeedbackListener = Com.Bugsee.Library.Contracts.Feedback.IFeedbackListener;

namespace BugseePlugin
{
    public static partial class BugseeFeedback
    {
        static partial void CreatePlatformNative(ref IFeedbackNative? native) => native = new BugseePlugin.Platforms.Droid.AndroidFeedbackNative();
    }
}

namespace BugseePlugin.Platforms.Droid
{
    /// <summary>
    /// THIN: the hand-written <c>FeedbackAccess</c> helper of the Android feedback binding (it makes the SDK's generic <c>ext(Feedback)</c> call in
    /// Java and never throws). The add-on's runtime dependencies are not declared by the binding (docs/facade/p1-bindings.md, "Not verified").
    /// </summary>
    internal sealed class AndroidFeedbackNative : IFeedbackNative
    {
        // the Java side holds the listener; this keeps the managed peer alive
        private Listener? _listener;

        public void Show() => FeedbackAccess.Show();

        public void SetGreeting(string? greeting) => FeedbackAccess.SetGreeting(greeting);

        public void SetHandlers(Action<string[]>? received, Action<string>? sent)
        {
            _listener = received == null && sent == null ? null : new Listener(received, sent);
            FeedbackAccess.SetListener(_listener);
        }

        private sealed class Listener : Java.Lang.Object, NativeFeedbackListener
        {
            private readonly Action<string[]>? _received;
            private readonly Action<string>? _sent;

            public Listener(Action<string[]>? received, Action<string>? sent)
            {
                _received = received;
                _sent = sent;
            }

            public void OnNewMessageSent(string message) => _sent?.Invoke(message);

            public void OnNewMessagesReceived(System.Collections.Generic.IList<string> newMessages)
            {
                if (_received != null)
                {
                    var copy = new string[newMessages.Count];
                    newMessages.CopyTo(copy, 0);
                    _received(copy);
                }
            }
        }
    }
}
