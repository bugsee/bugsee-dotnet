namespace BugseePlugin.Internal.Facade.Appearance
{
    internal sealed class RootAppearance : IBugseeAppearance
    {
        public static RootAppearance Instance { get; } = new RootAppearance();

        public IBugseeReportAppearance Report => ReportAppearance.Instance;

        public IBugseeFeedbackAppearance Feedback => FeedbackAppearance.Instance;
    }
}
