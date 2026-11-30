using System;
using System.Collections.Generic;

namespace BugseePlugin.Internal.Facade.Feedback
{
    /// <summary>
    /// Keeps what the app set (greeting, handler) and the registered feedback extension, and joins them in any order: a value set
    /// before the package registers is applied when it does. One hub per facade runtime. (Stub.)
    /// </summary>
    internal sealed class FeedbackHub : IFeedbackListener
    {
        public IFeedbackExtension? Extension => null;

        /// <summary>Raised for every message the user sent; subscribers are contained.</summary>
        public event Action<string>? MessageSent
        {
            add { }
            remove { }
        }

        public void Register(IFeedbackExtension? extension)
        {
        }

        public bool Show() => false;

        public void SetGreeting(string? greeting)
        {
        }

        public void SetHandler(BugseeNewFeedbackMessagesHandler? handler)
        {
        }

        public void OnMessagesReceived(IReadOnlyList<string?>? messages)
        {
        }

        public void OnMessageSent(string? message)
        {
        }
    }
}
