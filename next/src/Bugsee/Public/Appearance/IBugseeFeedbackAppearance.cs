namespace BugseePlugin
{
    /// <summary>Colors and texts of the Bugsee feedback screen. Values are <see cref="BugseeColor"/> (null means unset) or text.</summary>
    public interface IBugseeFeedbackAppearance
    {
        /// <summary>The color: action bar of the feedback screen.</summary>
        /// <remarks>Platforms: Android key Feedback::ActionBarColor; not available on iOS. A name the platform lacks: setting it does nothing (one debug warning), reading it returns null. Without a native SDK: setting does nothing, reading returns null. Never throws.</remarks>
        BugseeColor? ActionBarColor { get; set; }

        /// <summary>The color: action bar button background clicked of the feedback screen.</summary>
        /// <remarks>Platforms: Android key Feedback::ActionBarButtonBackgroundClickedColor; not available on iOS. A name the platform lacks: setting it does nothing (one debug warning), reading it returns null. Without a native SDK: setting does nothing, reading returns null. Never throws.</remarks>
        BugseeColor? ActionBarButtonBackgroundClickedColor { get; set; }

        /// <summary>The color: background of the feedback screen.</summary>
        /// <remarks>Platforms: Android key Feedback::BackgroundColor; iOS property feedbackBackgroundColor. A name the platform lacks: setting it does nothing (one debug warning), reading it returns null. Without a native SDK: setting does nothing, reading returns null. Never throws.</remarks>
        BugseeColor? BackgroundColor { get; set; }

        /// <summary>The color: incoming bubble of the feedback screen.</summary>
        /// <remarks>Platforms: Android key Feedback::IncomingBubbleColor; iOS property feedbackIncomingBubbleColor. A name the platform lacks: setting it does nothing (one debug warning), reading it returns null. Without a native SDK: setting does nothing, reading returns null. Never throws.</remarks>
        BugseeColor? IncomingBubbleColor { get; set; }

        /// <summary>The color: outgoing bubble of the feedback screen.</summary>
        /// <remarks>Platforms: Android key Feedback::OutgoingBubbleColor; iOS property feedbackOutgoingBubbleColor. A name the platform lacks: setting it does nothing (one debug warning), reading it returns null. Without a native SDK: setting does nothing, reading returns null. Never throws.</remarks>
        BugseeColor? OutgoingBubbleColor { get; set; }

        /// <summary>The color: incoming text of the feedback screen.</summary>
        /// <remarks>Platforms: Android key Feedback::IncomingTextColor; iOS property feedbackIncomingTextColor. A name the platform lacks: setting it does nothing (one debug warning), reading it returns null. Without a native SDK: setting does nothing, reading returns null. Never throws.</remarks>
        BugseeColor? IncomingTextColor { get; set; }

        /// <summary>The color: outgoing text of the feedback screen.</summary>
        /// <remarks>Platforms: Android key Feedback::OutgoingTextColor; iOS property feedbackOutgoingTextColor. A name the platform lacks: setting it does nothing (one debug warning), reading it returns null. Without a native SDK: setting does nothing, reading returns null. Never throws.</remarks>
        BugseeColor? OutgoingTextColor { get; set; }

        /// <summary>The color: date text of the feedback screen.</summary>
        /// <remarks>Platforms: Android key Feedback::DateTextColor; not available on iOS. A name the platform lacks: setting it does nothing (one debug warning), reading it returns null. Without a native SDK: setting does nothing, reading returns null. Never throws.</remarks>
        BugseeColor? DateTextColor { get; set; }

        /// <summary>The color: title text of the feedback screen.</summary>
        /// <remarks>Platforms: Android key Feedback::TitleTextColor; iOS property feedbackTitleTextColor. A name the platform lacks: setting it does nothing (one debug warning), reading it returns null. Without a native SDK: setting does nothing, reading returns null. Never throws.</remarks>
        BugseeColor? TitleTextColor { get; set; }

        /// <summary>The color: email skip text of the feedback screen.</summary>
        /// <remarks>Platforms: Android key Feedback::EmailSkipTextColor; not available on iOS. A name the platform lacks: setting it does nothing (one debug warning), reading it returns null. Without a native SDK: setting does nothing, reading returns null. Never throws.</remarks>
        BugseeColor? EmailSkipTextColor { get; set; }

        /// <summary>The color: email skip background clicked of the feedback screen.</summary>
        /// <remarks>Platforms: Android key Feedback::EmailSkipBackgroundClickedColor; not available on iOS. A name the platform lacks: setting it does nothing (one debug warning), reading it returns null. Without a native SDK: setting does nothing, reading returns null. Never throws.</remarks>
        BugseeColor? EmailSkipBackgroundClickedColor { get; set; }

        /// <summary>The color: email background of the feedback screen.</summary>
        /// <remarks>Platforms: Android key Feedback::EmailBackgroundColor; iOS property feedbackEmailBackgroundColor. A name the platform lacks: setting it does nothing (one debug warning), reading it returns null. Without a native SDK: setting does nothing, reading returns null. Never throws.</remarks>
        BugseeColor? EmailBackgroundColor { get; set; }

        /// <summary>The color: email continue not active of the feedback screen.</summary>
        /// <remarks>Platforms: Android key Feedback::EmailContinueNotActiveColor; iOS property feedbackEmailContinueNotActiveColor. A name the platform lacks: setting it does nothing (one debug warning), reading it returns null. Without a native SDK: setting does nothing, reading returns null. Never throws.</remarks>
        BugseeColor? EmailContinueNotActiveColor { get; set; }

        /// <summary>The color: email continue active of the feedback screen.</summary>
        /// <remarks>Platforms: Android key Feedback::EmailContinueActiveColor; iOS property feedbackEmailContinueActiveColor. A name the platform lacks: setting it does nothing (one debug warning), reading it returns null. Without a native SDK: setting does nothing, reading returns null. Never throws.</remarks>
        BugseeColor? EmailContinueActiveColor { get; set; }

        /// <summary>The color: email continue clicked of the feedback screen.</summary>
        /// <remarks>Platforms: Android key Feedback::EmailContinueClickedColor; not available on iOS. A name the platform lacks: setting it does nothing (one debug warning), reading it returns null. Without a native SDK: setting does nothing, reading returns null. Never throws.</remarks>
        BugseeColor? EmailContinueClickedColor { get; set; }

        /// <summary>The color: input text of the feedback screen.</summary>
        /// <remarks>Platforms: Android key Feedback::InputTextColor; iOS property feedbackInputTextColor. A name the platform lacks: setting it does nothing (one debug warning), reading it returns null. Without a native SDK: setting does nothing, reading returns null. Never throws.</remarks>
        BugseeColor? InputTextColor { get; set; }

        /// <summary>The color: input text hint of the feedback screen.</summary>
        /// <remarks>Platforms: Android key Feedback::InputTextHintColor; not available on iOS. A name the platform lacks: setting it does nothing (one debug warning), reading it returns null. Without a native SDK: setting does nothing, reading returns null. Never throws.</remarks>
        BugseeColor? InputTextHintColor { get; set; }

        /// <summary>The color: bottom delimiter of the feedback screen.</summary>
        /// <remarks>Platforms: Android key Feedback::BottomDelimiterColor; not available on iOS. A name the platform lacks: setting it does nothing (one debug warning), reading it returns null. Without a native SDK: setting does nothing, reading returns null. Never throws.</remarks>
        BugseeColor? BottomDelimiterColor { get; set; }

        /// <summary>The color: loading bar background of the feedback screen.</summary>
        /// <remarks>Platforms: Android key Feedback::LoadingBarBackgroundColor; not available on iOS. A name the platform lacks: setting it does nothing (one debug warning), reading it returns null. Without a native SDK: setting does nothing, reading returns null. Never throws.</remarks>
        BugseeColor? LoadingBarBackgroundColor { get; set; }

        /// <summary>The color: loading text of the feedback screen.</summary>
        /// <remarks>Platforms: Android key Feedback::LoadingTextColor; not available on iOS. A name the platform lacks: setting it does nothing (one debug warning), reading it returns null. Without a native SDK: setting does nothing, reading returns null. Never throws.</remarks>
        BugseeColor? LoadingTextColor { get; set; }

        /// <summary>The color: error text of the feedback screen.</summary>
        /// <remarks>Platforms: Android key Feedback::ErrorTextColor; not available on iOS. A name the platform lacks: setting it does nothing (one debug warning), reading it returns null. Without a native SDK: setting does nothing, reading returns null. Never throws.</remarks>
        BugseeColor? ErrorTextColor { get; set; }

        /// <summary>The color: version changed background of the feedback screen.</summary>
        /// <remarks>Platforms: Android key Feedback::VersionChangedBackgroundColor; not available on iOS. A name the platform lacks: setting it does nothing (one debug warning), reading it returns null. Without a native SDK: setting does nothing, reading returns null. Never throws.</remarks>
        BugseeColor? VersionChangedBackgroundColor { get; set; }

        /// <summary>The color: version changed text of the feedback screen.</summary>
        /// <remarks>Platforms: Android key Feedback::VersionChangedTextColor; not available on iOS. A name the platform lacks: setting it does nothing (one debug warning), reading it returns null. Without a native SDK: setting does nothing, reading returns null. Never throws.</remarks>
        BugseeColor? VersionChangedTextColor { get; set; }

        /// <summary>The color: bars of the feedback screen.</summary>
        /// <remarks>Platforms: not available on Android; iOS property feedbackBarsColor. A name the platform lacks: setting it does nothing (one debug warning), reading it returns null. Without a native SDK: setting does nothing, reading returns null. Never throws.</remarks>
        BugseeColor? BarsColor { get; set; }

        /// <summary>The color: email skip of the feedback screen.</summary>
        /// <remarks>Platforms: not available on Android; iOS property feedbackEmailSkipColor. A name the platform lacks: setting it does nothing (one debug warning), reading it returns null. Without a native SDK: setting does nothing, reading returns null. Never throws.</remarks>
        BugseeColor? EmailSkipColor { get; set; }

        /// <summary>The color: input background of the feedback screen.</summary>
        /// <remarks>Platforms: not available on Android; iOS property feedbackInputBackgroundColor. A name the platform lacks: setting it does nothing (one debug warning), reading it returns null. Without a native SDK: setting does nothing, reading returns null. Never throws.</remarks>
        BugseeColor? InputBackgroundColor { get; set; }

        /// <summary>The color: close button of the feedback screen.</summary>
        /// <remarks>Platforms: not available on Android; iOS property feedbackCloseButtonColor. A name the platform lacks: setting it does nothing (one debug warning), reading it returns null. Without a native SDK: setting does nothing, reading returns null. Never throws.</remarks>
        BugseeColor? CloseButtonColor { get; set; }

        /// <summary>The color: navigation bar of the feedback screen.</summary>
        /// <remarks>Platforms: not available on Android; iOS property feedbackNavigationBarColor. A name the platform lacks: setting it does nothing (one debug warning), reading it returns null. Without a native SDK: setting does nothing, reading returns null. Never throws.</remarks>
        BugseeColor? NavigationBarColor { get; set; }

        /// <summary>Old name of <see cref="VersionChangedTextColor"/>.</summary>
        /// <remarks>Without a native SDK: setting does nothing, reading returns null. Never throws.</remarks>
        [System.Obsolete("Renamed VersionChangedTextColor.", false)]
        BugseeColor? FeedbackVersionChangedTextColor { get; set; }
    }
}
