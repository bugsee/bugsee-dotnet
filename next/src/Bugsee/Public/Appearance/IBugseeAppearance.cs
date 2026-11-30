namespace BugseePlugin
{
    /// <summary>Appearance of the built-in Bugsee screens. Reach it through <see cref="Bugsee.Appearance"/>.</summary>
    public interface IBugseeAppearance
    {
        /// <summary>The report screen.</summary>
        /// <remarks>Without a native SDK: writes are dropped and reads return null. Never throws.</remarks>
        IBugseeReportAppearance Report { get; }

        /// <summary>The feedback screen. The native feedback screen exists only when the feedback package is installed; the values are kept by the SDK either way.</summary>
        /// <remarks>Without a native SDK: writes are dropped and reads return null. Never throws.</remarks>
        IBugseeFeedbackAppearance Feedback { get; }
    }
}
