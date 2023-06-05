namespace BugseePlugin
{
    /// <summary>
    /// Appearance properties wrapper
    /// </summary>
    public interface IBugseeAppearance
    {
        /// <summary>
        /// Reporting UI appearance options
        /// </summary>
        IBugseeReportAppearance Report { get; }
        /// <summary>
        /// Feedback UI appearance options
        /// </summary>
        IBugseeFeedbackAppearance Feedback { get; }
    }
}