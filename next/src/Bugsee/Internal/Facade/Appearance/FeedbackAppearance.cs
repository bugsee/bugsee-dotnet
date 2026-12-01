using BugseePlugin;

namespace BugseePlugin.Internal.Facade.Appearance
{
    internal sealed class FeedbackAppearance : IBugseeFeedbackAppearance
    {
        public static FeedbackAppearance Instance { get; } = new FeedbackAppearance();

        public BugseeColor? ActionBarColor { get => AppearanceAccess.GetColor(AppearanceArea.Feedback, nameof(ActionBarColor)); set => AppearanceAccess.SetColor(AppearanceArea.Feedback, nameof(ActionBarColor), value); }

        public BugseeColor? ActionBarButtonBackgroundClickedColor { get => AppearanceAccess.GetColor(AppearanceArea.Feedback, nameof(ActionBarButtonBackgroundClickedColor)); set => AppearanceAccess.SetColor(AppearanceArea.Feedback, nameof(ActionBarButtonBackgroundClickedColor), value); }

        public BugseeColor? BackgroundColor { get => AppearanceAccess.GetColor(AppearanceArea.Feedback, nameof(BackgroundColor)); set => AppearanceAccess.SetColor(AppearanceArea.Feedback, nameof(BackgroundColor), value); }

        public BugseeColor? IncomingBubbleColor { get => AppearanceAccess.GetColor(AppearanceArea.Feedback, nameof(IncomingBubbleColor)); set => AppearanceAccess.SetColor(AppearanceArea.Feedback, nameof(IncomingBubbleColor), value); }

        public BugseeColor? OutgoingBubbleColor { get => AppearanceAccess.GetColor(AppearanceArea.Feedback, nameof(OutgoingBubbleColor)); set => AppearanceAccess.SetColor(AppearanceArea.Feedback, nameof(OutgoingBubbleColor), value); }

        public BugseeColor? IncomingTextColor { get => AppearanceAccess.GetColor(AppearanceArea.Feedback, nameof(IncomingTextColor)); set => AppearanceAccess.SetColor(AppearanceArea.Feedback, nameof(IncomingTextColor), value); }

        public BugseeColor? OutgoingTextColor { get => AppearanceAccess.GetColor(AppearanceArea.Feedback, nameof(OutgoingTextColor)); set => AppearanceAccess.SetColor(AppearanceArea.Feedback, nameof(OutgoingTextColor), value); }

        public BugseeColor? DateTextColor { get => AppearanceAccess.GetColor(AppearanceArea.Feedback, nameof(DateTextColor)); set => AppearanceAccess.SetColor(AppearanceArea.Feedback, nameof(DateTextColor), value); }

        public BugseeColor? TitleTextColor { get => AppearanceAccess.GetColor(AppearanceArea.Feedback, nameof(TitleTextColor)); set => AppearanceAccess.SetColor(AppearanceArea.Feedback, nameof(TitleTextColor), value); }

        public BugseeColor? EmailSkipTextColor { get => AppearanceAccess.GetColor(AppearanceArea.Feedback, nameof(EmailSkipTextColor)); set => AppearanceAccess.SetColor(AppearanceArea.Feedback, nameof(EmailSkipTextColor), value); }

        public BugseeColor? EmailSkipBackgroundClickedColor { get => AppearanceAccess.GetColor(AppearanceArea.Feedback, nameof(EmailSkipBackgroundClickedColor)); set => AppearanceAccess.SetColor(AppearanceArea.Feedback, nameof(EmailSkipBackgroundClickedColor), value); }

        public BugseeColor? EmailBackgroundColor { get => AppearanceAccess.GetColor(AppearanceArea.Feedback, nameof(EmailBackgroundColor)); set => AppearanceAccess.SetColor(AppearanceArea.Feedback, nameof(EmailBackgroundColor), value); }

        public BugseeColor? EmailContinueNotActiveColor { get => AppearanceAccess.GetColor(AppearanceArea.Feedback, nameof(EmailContinueNotActiveColor)); set => AppearanceAccess.SetColor(AppearanceArea.Feedback, nameof(EmailContinueNotActiveColor), value); }

        public BugseeColor? EmailContinueActiveColor { get => AppearanceAccess.GetColor(AppearanceArea.Feedback, nameof(EmailContinueActiveColor)); set => AppearanceAccess.SetColor(AppearanceArea.Feedback, nameof(EmailContinueActiveColor), value); }

        public BugseeColor? EmailContinueClickedColor { get => AppearanceAccess.GetColor(AppearanceArea.Feedback, nameof(EmailContinueClickedColor)); set => AppearanceAccess.SetColor(AppearanceArea.Feedback, nameof(EmailContinueClickedColor), value); }

        public BugseeColor? InputTextColor { get => AppearanceAccess.GetColor(AppearanceArea.Feedback, nameof(InputTextColor)); set => AppearanceAccess.SetColor(AppearanceArea.Feedback, nameof(InputTextColor), value); }

        public BugseeColor? InputTextHintColor { get => AppearanceAccess.GetColor(AppearanceArea.Feedback, nameof(InputTextHintColor)); set => AppearanceAccess.SetColor(AppearanceArea.Feedback, nameof(InputTextHintColor), value); }

        public BugseeColor? BottomDelimiterColor { get => AppearanceAccess.GetColor(AppearanceArea.Feedback, nameof(BottomDelimiterColor)); set => AppearanceAccess.SetColor(AppearanceArea.Feedback, nameof(BottomDelimiterColor), value); }

        public BugseeColor? LoadingBarBackgroundColor { get => AppearanceAccess.GetColor(AppearanceArea.Feedback, nameof(LoadingBarBackgroundColor)); set => AppearanceAccess.SetColor(AppearanceArea.Feedback, nameof(LoadingBarBackgroundColor), value); }

        public BugseeColor? LoadingTextColor { get => AppearanceAccess.GetColor(AppearanceArea.Feedback, nameof(LoadingTextColor)); set => AppearanceAccess.SetColor(AppearanceArea.Feedback, nameof(LoadingTextColor), value); }

        public BugseeColor? ErrorTextColor { get => AppearanceAccess.GetColor(AppearanceArea.Feedback, nameof(ErrorTextColor)); set => AppearanceAccess.SetColor(AppearanceArea.Feedback, nameof(ErrorTextColor), value); }

        public BugseeColor? VersionChangedBackgroundColor { get => AppearanceAccess.GetColor(AppearanceArea.Feedback, nameof(VersionChangedBackgroundColor)); set => AppearanceAccess.SetColor(AppearanceArea.Feedback, nameof(VersionChangedBackgroundColor), value); }

        public BugseeColor? VersionChangedTextColor { get => AppearanceAccess.GetColor(AppearanceArea.Feedback, nameof(VersionChangedTextColor)); set => AppearanceAccess.SetColor(AppearanceArea.Feedback, nameof(VersionChangedTextColor), value); }

        public BugseeColor? BarsColor { get => AppearanceAccess.GetColor(AppearanceArea.Feedback, nameof(BarsColor)); set => AppearanceAccess.SetColor(AppearanceArea.Feedback, nameof(BarsColor), value); }

        public BugseeColor? EmailSkipColor { get => AppearanceAccess.GetColor(AppearanceArea.Feedback, nameof(EmailSkipColor)); set => AppearanceAccess.SetColor(AppearanceArea.Feedback, nameof(EmailSkipColor), value); }

        public BugseeColor? InputBackgroundColor { get => AppearanceAccess.GetColor(AppearanceArea.Feedback, nameof(InputBackgroundColor)); set => AppearanceAccess.SetColor(AppearanceArea.Feedback, nameof(InputBackgroundColor), value); }

        public BugseeColor? CloseButtonColor { get => AppearanceAccess.GetColor(AppearanceArea.Feedback, nameof(CloseButtonColor)); set => AppearanceAccess.SetColor(AppearanceArea.Feedback, nameof(CloseButtonColor), value); }

        public BugseeColor? NavigationBarColor { get => AppearanceAccess.GetColor(AppearanceArea.Feedback, nameof(NavigationBarColor)); set => AppearanceAccess.SetColor(AppearanceArea.Feedback, nameof(NavigationBarColor), value); }

        [System.Obsolete("Renamed VersionChangedTextColor.", false)]
        public BugseeColor? FeedbackVersionChangedTextColor { get => VersionChangedTextColor; set => VersionChangedTextColor = value; }
    }
}
