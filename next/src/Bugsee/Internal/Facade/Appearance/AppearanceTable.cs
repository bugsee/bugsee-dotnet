using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Safety;

namespace BugseePlugin.Internal.Facade.Appearance
{
    internal enum AppearanceArea
    {
        Report = 0,
        Feedback = 1,
    }

    internal enum AppearanceValueKind
    {
        Color = 0,
        Text = 1,
    }

    /// <summary>
    /// One appearance name and what it is called natively. Android keys and iOS property names are extracted from the pinned SDKs
    /// (tests/Bugsee.Tests/Facade/Appearance/Fixtures); <see cref="IosApplied"/> is false for a property the iOS header marks
    /// "Not applied" (accepted by the SDK, not used).
    /// </summary>
    internal sealed record AppearanceEntry(AppearanceArea Area, string Name, AppearanceValueKind Kind, string? AndroidKey, string? IosKey, bool IosApplied)
    {
        /// <summary>The native key for <paramref name="platform"/>, or null when that platform has no such name (or does not apply it).</summary>
        public string? KeyFor(NativePlatform? platform) => platform switch
        {
            NativePlatform.Android => AndroidKey,
            NativePlatform.Ios => IosApplied ? IosKey : null,
            _ => null,
        };
    }

    internal static class AppearanceTable
    {
        public static IReadOnlyList<AppearanceEntry> Entries { get; } = new AppearanceEntry[]
        {
            new AppearanceEntry(AppearanceArea.Report, "ActionBarButtonBackgroundClickedColor", AppearanceValueKind.Color, "Report::ActionBarButtonBackgroundClickedColor", null, true),
            new AppearanceEntry(AppearanceArea.Report, "ActionBarColor", AppearanceValueKind.Color, "Report::ActionBarColor", null, true),
            new AppearanceEntry(AppearanceArea.Report, "ActionBarTextColor", AppearanceValueKind.Color, "Report::ActionBarTextColor", null, true),
            new AppearanceEntry(AppearanceArea.Report, "BackgroundColor", AppearanceValueKind.Color, "Report::BackgroundColor", "reportBackgroundColor", true),
            new AppearanceEntry(AppearanceArea.Report, "CellBackgroundColor", AppearanceValueKind.Color, null, "reportCellBackgroundColor", true),
            new AppearanceEntry(AppearanceArea.Report, "CloseButtonColor", AppearanceValueKind.Color, null, "reportCloseButtonColor", false),
            new AppearanceEntry(AppearanceArea.Report, "EditTextBackgroundColor", AppearanceValueKind.Color, "Report::EditTextBackgroundColor", null, true),
            new AppearanceEntry(AppearanceArea.Report, "HintColor", AppearanceValueKind.Color, "Report::HintColor", null, true),
            new AppearanceEntry(AppearanceArea.Report, "NavigationBarColor", AppearanceValueKind.Color, null, "reportNavigationBarColor", true),
            new AppearanceEntry(AppearanceArea.Report, "PlaceholderColor", AppearanceValueKind.Color, null, "reportPlaceholderColor", true),
            new AppearanceEntry(AppearanceArea.Report, "SendButtonColor", AppearanceValueKind.Color, null, "reportSendButtonColor", false),
            new AppearanceEntry(AppearanceArea.Report, "SeverityLabelActiveColor", AppearanceValueKind.Color, "Report::SeverityLabelActiveColor", null, true),
            new AppearanceEntry(AppearanceArea.Report, "TextColor", AppearanceValueKind.Color, "Report::TextColor", "reportTextColor", true),
            new AppearanceEntry(AppearanceArea.Report, "VersionColor", AppearanceValueKind.Color, "Report::VersionColor", "reportVersionColor", true),
            new AppearanceEntry(AppearanceArea.Report, "SummaryPlaceholder", AppearanceValueKind.Text, "Report::SummaryPlaceholder", "reportSummaryPlaceholder", true),
            new AppearanceEntry(AppearanceArea.Report, "DescriptionPlaceholder", AppearanceValueKind.Text, "Report::DescriptionPlaceholder", "reportDescriptionPlaceholder", true),
            new AppearanceEntry(AppearanceArea.Report, "LabelsPlaceholder", AppearanceValueKind.Text, "Report::LabelsPlaceholder", "reportLabelsPlaceholder", true),
            new AppearanceEntry(AppearanceArea.Report, "EmailPlaceholder", AppearanceValueKind.Text, "Report::EmailPlaceholder", "reportEmailPlaceholder", true),
            new AppearanceEntry(AppearanceArea.Feedback, "ActionBarColor", AppearanceValueKind.Color, "Feedback::ActionBarColor", null, true),
            new AppearanceEntry(AppearanceArea.Feedback, "ActionBarButtonBackgroundClickedColor", AppearanceValueKind.Color, "Feedback::ActionBarButtonBackgroundClickedColor", null, true),
            new AppearanceEntry(AppearanceArea.Feedback, "BackgroundColor", AppearanceValueKind.Color, "Feedback::BackgroundColor", "feedbackBackgroundColor", true),
            new AppearanceEntry(AppearanceArea.Feedback, "IncomingBubbleColor", AppearanceValueKind.Color, "Feedback::IncomingBubbleColor", "feedbackIncomingBubbleColor", true),
            new AppearanceEntry(AppearanceArea.Feedback, "OutgoingBubbleColor", AppearanceValueKind.Color, "Feedback::OutgoingBubbleColor", "feedbackOutgoingBubbleColor", true),
            new AppearanceEntry(AppearanceArea.Feedback, "IncomingTextColor", AppearanceValueKind.Color, "Feedback::IncomingTextColor", "feedbackIncomingTextColor", true),
            new AppearanceEntry(AppearanceArea.Feedback, "OutgoingTextColor", AppearanceValueKind.Color, "Feedback::OutgoingTextColor", "feedbackOutgoingTextColor", true),
            new AppearanceEntry(AppearanceArea.Feedback, "DateTextColor", AppearanceValueKind.Color, "Feedback::DateTextColor", null, true),
            new AppearanceEntry(AppearanceArea.Feedback, "TitleTextColor", AppearanceValueKind.Color, "Feedback::TitleTextColor", "feedbackTitleTextColor", true),
            new AppearanceEntry(AppearanceArea.Feedback, "EmailSkipTextColor", AppearanceValueKind.Color, "Feedback::EmailSkipTextColor", null, true),
            new AppearanceEntry(AppearanceArea.Feedback, "EmailSkipBackgroundClickedColor", AppearanceValueKind.Color, "Feedback::EmailSkipBackgroundClickedColor", null, true),
            new AppearanceEntry(AppearanceArea.Feedback, "EmailBackgroundColor", AppearanceValueKind.Color, "Feedback::EmailBackgroundColor", "feedbackEmailBackgroundColor", true),
            new AppearanceEntry(AppearanceArea.Feedback, "EmailContinueNotActiveColor", AppearanceValueKind.Color, "Feedback::EmailContinueNotActiveColor", "feedbackEmailContinueNotActiveColor", true),
            new AppearanceEntry(AppearanceArea.Feedback, "EmailContinueActiveColor", AppearanceValueKind.Color, "Feedback::EmailContinueActiveColor", "feedbackEmailContinueActiveColor", true),
            new AppearanceEntry(AppearanceArea.Feedback, "EmailContinueClickedColor", AppearanceValueKind.Color, "Feedback::EmailContinueClickedColor", null, true),
            new AppearanceEntry(AppearanceArea.Feedback, "InputTextColor", AppearanceValueKind.Color, "Feedback::InputTextColor", "feedbackInputTextColor", true),
            new AppearanceEntry(AppearanceArea.Feedback, "InputTextHintColor", AppearanceValueKind.Color, "Feedback::InputTextHintColor", null, true),
            new AppearanceEntry(AppearanceArea.Feedback, "BottomDelimiterColor", AppearanceValueKind.Color, "Feedback::BottomDelimiterColor", null, true),
            new AppearanceEntry(AppearanceArea.Feedback, "LoadingBarBackgroundColor", AppearanceValueKind.Color, "Feedback::LoadingBarBackgroundColor", null, true),
            new AppearanceEntry(AppearanceArea.Feedback, "LoadingTextColor", AppearanceValueKind.Color, "Feedback::LoadingTextColor", null, true),
            new AppearanceEntry(AppearanceArea.Feedback, "ErrorTextColor", AppearanceValueKind.Color, "Feedback::ErrorTextColor", null, true),
            new AppearanceEntry(AppearanceArea.Feedback, "VersionChangedBackgroundColor", AppearanceValueKind.Color, "Feedback::VersionChangedBackgroundColor", null, true),
            new AppearanceEntry(AppearanceArea.Feedback, "VersionChangedTextColor", AppearanceValueKind.Color, "Feedback::VersionChangedTextColor", null, true),
            new AppearanceEntry(AppearanceArea.Feedback, "BarsColor", AppearanceValueKind.Color, null, "feedbackBarsColor", true),
            new AppearanceEntry(AppearanceArea.Feedback, "EmailSkipColor", AppearanceValueKind.Color, null, "feedbackEmailSkipColor", true),
            new AppearanceEntry(AppearanceArea.Feedback, "InputBackgroundColor", AppearanceValueKind.Color, null, "feedbackInputBackgroundColor", true),
            new AppearanceEntry(AppearanceArea.Feedback, "CloseButtonColor", AppearanceValueKind.Color, null, "feedbackCloseButtonColor", true),
            new AppearanceEntry(AppearanceArea.Feedback, "NavigationBarColor", AppearanceValueKind.Color, null, "feedbackNavigationBarColor", true),
        };

        public static AppearanceEntry? Find(AppearanceArea area, string name)
        {
            foreach (var e in Entries)
            {
                if (e.Area == area && string.Equals(e.Name, name, StringComparison.Ordinal))
                {
                    return e;
                }
            }
            return null;
        }
    }
}
