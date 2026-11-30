using System;

namespace BugseePlugin.Internal.Facade.Feedback
{
    /// <summary>Adapts the platform glue to the <see cref="IFeedbackExtension"/> the hub drives. A listener that throws never unwinds into native code.</summary>
    internal sealed class FeedbackNativeAdapter : IFeedbackExtension
    {
        private readonly IFeedbackNative _native;

        public FeedbackNativeAdapter(IFeedbackNative native)
        {
            _native = native ?? throw new ArgumentNullException(nameof(native));
        }

        public void Show() => throw new NotImplementedException();

        public void SetGreeting(string? greeting) => throw new NotImplementedException();

        public void SetListener(IFeedbackListener? listener) => throw new NotImplementedException();
    }
}
