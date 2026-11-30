namespace BugseePlugin
{
    public partial interface IBugsee
    {
        /// <summary>See <see cref="Bugsee.ShowFeedbackUI"/>.</summary>
        void ShowFeedbackUI();

        /// <summary>See <see cref="Bugsee.SetFeedbackGreetingMessage"/>.</summary>
        void SetFeedbackGreetingMessage(string? message);

        /// <summary>See <see cref="Bugsee.SetNewFeedbackMessagesHandler"/>.</summary>
        void SetNewFeedbackMessagesHandler(BugseeNewFeedbackMessagesHandler? handler);
    }
}

namespace BugseePlugin.Internal.Facade.Core
{
    internal sealed partial class BugseeInstance
    {
        public void ShowFeedbackUI() => Bugsee.ShowFeedbackUI();

        public void SetFeedbackGreetingMessage(string? message) => Bugsee.SetFeedbackGreetingMessage(message);

        public void SetNewFeedbackMessagesHandler(BugseeNewFeedbackMessagesHandler? handler) => Bugsee.SetNewFeedbackMessagesHandler(handler);
    }
}
