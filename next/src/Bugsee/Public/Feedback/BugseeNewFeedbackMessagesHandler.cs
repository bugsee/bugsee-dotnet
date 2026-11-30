namespace BugseePlugin
{
    /// <summary>Called when new feedback messages from the Bugsee team have arrived in the feedback chat.</summary>
    /// <param name="messages">The new messages' text, oldest first. Never null or empty.</param>
    /// <remarks>
    /// Called on a thread the SDK chooses (not necessarily the UI thread), never from inside a Bugsee call of yours. If it throws,
    /// the exception is contained and one debug warning (naming the exception class only) is written.
    /// </remarks>
    public delegate void BugseeNewFeedbackMessagesHandler(string[] messages);
}
