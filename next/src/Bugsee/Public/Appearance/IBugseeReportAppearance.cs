namespace BugseePlugin
{
    /// <summary>Colors and texts of the Bugsee report screen. Values are <see cref="BugseeColor"/> (null means unset) or text.</summary>
    public interface IBugseeReportAppearance
    {
        /// <summary>The color: action bar button background clicked of the report screen.</summary>
        /// <remarks>Platforms: Android key Report::ActionBarButtonBackgroundClickedColor; not available on iOS. A name the platform lacks: setting it does nothing (one debug warning), reading it returns null. Without a native SDK: setting does nothing, reading returns null. Never throws.</remarks>
        BugseeColor? ActionBarButtonBackgroundClickedColor { get; set; }

        /// <summary>The color: action bar of the report screen.</summary>
        /// <remarks>Platforms: Android key Report::ActionBarColor; not available on iOS. A name the platform lacks: setting it does nothing (one debug warning), reading it returns null. Without a native SDK: setting does nothing, reading returns null. Never throws.</remarks>
        BugseeColor? ActionBarColor { get; set; }

        /// <summary>The color: action bar text of the report screen.</summary>
        /// <remarks>Platforms: Android key Report::ActionBarTextColor; not available on iOS. A name the platform lacks: setting it does nothing (one debug warning), reading it returns null. Without a native SDK: setting does nothing, reading returns null. Never throws.</remarks>
        BugseeColor? ActionBarTextColor { get; set; }

        /// <summary>The color: background of the report screen.</summary>
        /// <remarks>Platforms: Android key Report::BackgroundColor; iOS property reportBackgroundColor. A name the platform lacks: setting it does nothing (one debug warning), reading it returns null. Without a native SDK: setting does nothing, reading returns null. Never throws.</remarks>
        BugseeColor? BackgroundColor { get; set; }

        /// <summary>The color: cell background of the report screen.</summary>
        /// <remarks>Platforms: not available on Android; iOS property reportCellBackgroundColor. A name the platform lacks: setting it does nothing (one debug warning), reading it returns null. Without a native SDK: setting does nothing, reading returns null. Never throws.</remarks>
        BugseeColor? CellBackgroundColor { get; set; }

        /// <summary>The color: close button of the report screen.</summary>
        /// <remarks>Platforms: not available on Android; iOS property reportCloseButtonColor (deprecated there: the SDK does not apply it). A name the platform lacks: setting it does nothing (one debug warning), reading it returns null. Without a native SDK: setting does nothing, reading returns null. Never throws.</remarks>
        BugseeColor? CloseButtonColor { get; set; }

        /// <summary>The color: edit text background of the report screen.</summary>
        /// <remarks>Platforms: Android key Report::EditTextBackgroundColor; not available on iOS. A name the platform lacks: setting it does nothing (one debug warning), reading it returns null. Without a native SDK: setting does nothing, reading returns null. Never throws.</remarks>
        BugseeColor? EditTextBackgroundColor { get; set; }

        /// <summary>The color: hint of the report screen.</summary>
        /// <remarks>Platforms: Android key Report::HintColor; not available on iOS. A name the platform lacks: setting it does nothing (one debug warning), reading it returns null. Without a native SDK: setting does nothing, reading returns null. Never throws.</remarks>
        BugseeColor? HintColor { get; set; }

        /// <summary>The color: navigation bar of the report screen.</summary>
        /// <remarks>Platforms: not available on Android; iOS property reportNavigationBarColor. A name the platform lacks: setting it does nothing (one debug warning), reading it returns null. Without a native SDK: setting does nothing, reading returns null. Never throws.</remarks>
        BugseeColor? NavigationBarColor { get; set; }

        /// <summary>The color: placeholder of the report screen.</summary>
        /// <remarks>Platforms: not available on Android; iOS property reportPlaceholderColor. A name the platform lacks: setting it does nothing (one debug warning), reading it returns null. Without a native SDK: setting does nothing, reading returns null. Never throws.</remarks>
        BugseeColor? PlaceholderColor { get; set; }

        /// <summary>The color: send button of the report screen.</summary>
        /// <remarks>Platforms: not available on Android; iOS property reportSendButtonColor (deprecated there: the SDK does not apply it). A name the platform lacks: setting it does nothing (one debug warning), reading it returns null. Without a native SDK: setting does nothing, reading returns null. Never throws.</remarks>
        BugseeColor? SendButtonColor { get; set; }

        /// <summary>The color: severity label active of the report screen.</summary>
        /// <remarks>Platforms: Android key Report::SeverityLabelActiveColor; not available on iOS. A name the platform lacks: setting it does nothing (one debug warning), reading it returns null. Without a native SDK: setting does nothing, reading returns null. Never throws.</remarks>
        BugseeColor? SeverityLabelActiveColor { get; set; }

        /// <summary>The color: text of the report screen.</summary>
        /// <remarks>Platforms: Android key Report::TextColor; iOS property reportTextColor. A name the platform lacks: setting it does nothing (one debug warning), reading it returns null. Without a native SDK: setting does nothing, reading returns null. Never throws.</remarks>
        BugseeColor? TextColor { get; set; }

        /// <summary>The color: version of the report screen.</summary>
        /// <remarks>Platforms: Android key Report::VersionColor; iOS property reportVersionColor. A name the platform lacks: setting it does nothing (one debug warning), reading it returns null. Without a native SDK: setting does nothing, reading returns null. Never throws.</remarks>
        BugseeColor? VersionColor { get; set; }

        /// <summary>The text shown as the summary placeholder of the report screen.</summary>
        /// <remarks>Platforms: Android key Report::SummaryPlaceholder; iOS property reportSummaryPlaceholder. A name the platform lacks: setting it does nothing (one debug warning), reading it returns null. Without a native SDK: setting does nothing, reading returns null. Never throws.</remarks>
        string? SummaryPlaceholder { get; set; }

        /// <summary>The text shown as the description placeholder of the report screen.</summary>
        /// <remarks>Platforms: Android key Report::DescriptionPlaceholder; iOS property reportDescriptionPlaceholder. A name the platform lacks: setting it does nothing (one debug warning), reading it returns null. Without a native SDK: setting does nothing, reading returns null. Never throws.</remarks>
        string? DescriptionPlaceholder { get; set; }

        /// <summary>The text shown as the labels placeholder of the report screen.</summary>
        /// <remarks>Platforms: Android key Report::LabelsPlaceholder; iOS property reportLabelsPlaceholder. A name the platform lacks: setting it does nothing (one debug warning), reading it returns null. Without a native SDK: setting does nothing, reading returns null. Never throws.</remarks>
        string? LabelsPlaceholder { get; set; }

        /// <summary>The text shown as the email placeholder of the report screen.</summary>
        /// <remarks>Platforms: Android key Report::EmailPlaceholder; iOS property reportEmailPlaceholder. A name the platform lacks: setting it does nothing (one debug warning), reading it returns null. Without a native SDK: setting does nothing, reading returns null. Never throws.</remarks>
        string? EmailPlaceholder { get; set; }
    }
}
