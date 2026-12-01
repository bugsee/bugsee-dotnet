// Old-style customer code for the feedback area (module P6).
using BugseePlugin;

namespace MyApp
{
    internal static class FeedbackProbe
    {
        internal static void Run()
        {
            Bugsee.ShowFeedbackUI();
            Bugsee.SetFeedbackGreetingMessage("Hi, how can we help?");
            Bugsee.SetNewFeedbackMessagesHandler(messages =>
            {
                foreach (string message in messages)
                {
                    _ = message.Length;
                }
            });
            Bugsee.SetNewFeedbackMessagesHandler(null);
        }
    }
}
