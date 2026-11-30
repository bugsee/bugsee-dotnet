using System;

namespace BugseePlugin.Internal.Facade.Feedback
{
    /// <summary>Adapts the platform glue to the <see cref="IFeedbackExtension"/> the hub drives. A listener that throws never unwinds into native code.</summary>
    internal sealed class FeedbackNativeAdapter : IFeedbackExtension
    {
        private readonly IFeedbackNative _native;
        private IFeedbackListener? _listener;

        public FeedbackNativeAdapter(IFeedbackNative native)
        {
            _native = native ?? throw new ArgumentNullException(nameof(native));
        }

        public void Show() => _native.Show();

        public void SetGreeting(string? greeting) => _native.SetGreeting(greeting);

        public void SetListener(IFeedbackListener? listener)
        {
            _listener = listener;
            if (listener == null)
            {
                _native.SetHandlers(null, null);
                return;
            }

            // A handler of a replaced listener goes quiet: it forwards only while its listener is the current one.
            _native.SetHandlers(
                texts =>
                {
                    if (!ReferenceEquals(_listener, listener)) return;
                    try
                    {
                        listener.OnMessagesReceived(texts ?? Array.Empty<string>());
                    }
                    catch (Exception)
                    {
                        // never unwind into native code; nothing of the exception is kept
                    }
                },
                text =>
                {
                    if (!ReferenceEquals(_listener, listener)) return;
                    try
                    {
                        listener.OnMessageSent(text);
                    }
                    catch (Exception)
                    {
                    }
                });
        }
    }
}
