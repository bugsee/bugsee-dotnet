using System;
using BugseePlugin.Internals;

namespace BugseePlugin.Internals
{
    internal sealed class BugseeFeedbackAppearance : AppearanceBase, IBugseeFeedbackAppearance
    {
        private IBugseeAppearance baseAppearance;

        internal BugseeFeedbackAppearance(
            IBugseeAppearance baseAppearance,
            Func<BugseeAppearanceProperties, Tuple<IBugseeColor?, string?>?, Tuple<IBugseeColor, string?>> getSetHandler
            ) : base(getSetHandler)
        {
            this.baseAppearance = baseAppearance;
        }


        #region Common

        /// <summary>
        /// Gets or sets the color of the background.
        /// </summary>
        /// <value>The color of the background.</value>
        public IBugseeColor BackgroundColor
        {
            get => g(BugseeAppearanceProperties.FeedbackBackgroundColor).Item1;
            set => s(BugseeAppearanceProperties.FeedbackBackgroundColor, Tuple.Create<IBugseeColor?, string?>(value, null));
        }

        /// <summary>
        /// Gets or sets the color of the incoming bubble.
        /// </summary>
        /// <value>The color of the incoming bubble.</value>
        public IBugseeColor IncomingBubbleColor
        {
            get => g(BugseeAppearanceProperties.FeedbackIncomingBubbleColor).Item1;
            set => s(BugseeAppearanceProperties.FeedbackIncomingBubbleColor, Tuple.Create<IBugseeColor?, string?>(value, null));
        }

        /// <summary>
        /// Gets or sets the color of the outgoing bubble.
        /// </summary>
        /// <value>The color of the outgoing bubble.</value>
        public IBugseeColor OutgoingBubbleColor
        {
            get => g(BugseeAppearanceProperties.FeedbackOutgoingBubbleColor).Item1;
            set => s(BugseeAppearanceProperties.FeedbackOutgoingBubbleColor, Tuple.Create<IBugseeColor?, string?>(value, null));
        }

        /// <summary>
        /// Gets or sets the color of the incoming text.
        /// </summary>
        /// <value>The color of the incoming text.</value>
        public IBugseeColor IncomingTextColor
        {
            get => g(BugseeAppearanceProperties.FeedbackIncomingTextColor).Item1;
            set => s(BugseeAppearanceProperties.FeedbackIncomingTextColor, Tuple.Create<IBugseeColor?, string?>(value, null));
        }

        /// <summary>
        /// Gets or sets the color of the outgoing text.
        /// </summary>
        /// <value>The color of the outgoing text.</value>
        public IBugseeColor OutgoingTextColor
        {
            get => g(BugseeAppearanceProperties.FeedbackOutgoingTextColor).Item1;
            set => s(BugseeAppearanceProperties.FeedbackOutgoingTextColor, Tuple.Create<IBugseeColor?, string?>(value, null));
        }

        /// <summary>
        /// Gets or sets the color of the title text.
        /// </summary>
        /// <value>The color of the title text.</value>
        public IBugseeColor TitleTextColor
        {
            get => g(BugseeAppearanceProperties.FeedbackTitleTextColor).Item1;
            set => s(BugseeAppearanceProperties.FeedbackTitleTextColor, Tuple.Create<IBugseeColor?, string?>(value, null));
        }

        /// <summary>
        /// Ask for email popup skip button text color
        /// </summary>
        /// <value>The color of the email skip.</value>
        public IBugseeColor EmailSkipColor
        {
            get => g(BugseeAppearanceProperties.FeedbackEmailSkipColor).Item1;
            set => s(BugseeAppearanceProperties.FeedbackEmailSkipColor, Tuple.Create<IBugseeColor?, string?>(value, null));
        }

        /// <summary>
        /// Ask for email popup background color
        /// </summary>
        /// <value>The color of the email background.</value>
        public IBugseeColor EmailBackgroundColor
        {
            get => g(BugseeAppearanceProperties.FeedbackEmailBackgroundColor).Item1;
            set => s(BugseeAppearanceProperties.FeedbackEmailBackgroundColor, Tuple.Create<IBugseeColor?, string?>(value, null));
        }

        /// <summary>
        /// Ask for email continue not active button background color
        /// </summary>
        /// <value>The color of the email continue not active.</value>
        public IBugseeColor EmailContinueNotActiveColor
        {
            get => g(BugseeAppearanceProperties.FeedbackEmailContinueNotActiveColor).Item1;
            set => s(BugseeAppearanceProperties.FeedbackEmailContinueNotActiveColor, Tuple.Create<IBugseeColor?, string?>(value, null));
        }

        /// <summary>
        /// Ask for email continue button background color
        /// </summary>
        /// <value>The color of the email continue active.</value>
        public IBugseeColor EmailContinueActiveColor
        {
            get => g(BugseeAppearanceProperties.FeedbackEmailContinueActiveColor).Item1;
            set => s(BugseeAppearanceProperties.FeedbackEmailContinueActiveColor, Tuple.Create<IBugseeColor?, string?>(value, null));
        }

        #endregion

        #region iOS

        /// <summary>
        /// iOS: Navigation bar and bottom bar colors
        /// </summary>
        /// <value>The color of the bars.</value>
        public IBugseeColor BarsColor
        {
            get => g(BugseeAppearanceProperties.FeedbackBarsColor).Item1;
            set => s(BugseeAppearanceProperties.FeedbackBarsColor, Tuple.Create<IBugseeColor?, string?>(value, null));
        }

        /// <summary>
        /// iOS: Gets or sets the color of the input text.
        /// </summary>
        /// <value>The color of the input text.</value>
        public IBugseeColor InputTextColor
        {
            get => g(BugseeAppearanceProperties.FeedbackInputTextColor).Item1;
            set => s(BugseeAppearanceProperties.FeedbackInputTextColor, Tuple.Create<IBugseeColor?, string?>(value, null));
        }

        /// <summary>
        /// iOS: Gets or sets the color of the close button.
        /// </summary>
        /// <value>The color of the close button.</value>
        public IBugseeColor CloseButtonColor
        {
            get => g(BugseeAppearanceProperties.FeedbackCloseButtonColor).Item1;
            set => s(BugseeAppearanceProperties.FeedbackCloseButtonColor, Tuple.Create<IBugseeColor?, string?>(value, null));
        }

        /// <summary>
        /// iOS: Gets or sets the color of the navigation bar.
        /// </summary>
        /// <value>The color of the navigation bar.</value>
        public IBugseeColor NavigationBarColor
        {
            get => g(BugseeAppearanceProperties.FeedbackNavigationBarColor).Item1;
            set => s(BugseeAppearanceProperties.FeedbackNavigationBarColor, Tuple.Create<IBugseeColor?, string?>(value, null));
        }

        #endregion

        #region Android

        /// <summary>
        /// Android: Action bar background color in Feedback UI
        /// </summary>
        /// <value>The color of the action bar.</value>
        public IBugseeColor ActionBarColor
        {
            get => g(BugseeAppearanceProperties.FeedbackActionBarColor).Item1;
            set => s(BugseeAppearanceProperties.FeedbackActionBarColor, Tuple.Create<IBugseeColor?, string?>(value, null));
        }

        /// <summary>
        /// Android: Action bar buttons background color in clicked state in Feedback UI
        /// </summary>
        /// <value>The color of the action bar button background clicked.</value>
        public IBugseeColor ActionBarButtonBackgroundClickedColor
        {
            get => g(BugseeAppearanceProperties.FeedbackActionBarButtonBackgroundClickedColor).Item1;
            set => s(BugseeAppearanceProperties.FeedbackActionBarButtonBackgroundClickedColor, Tuple.Create<IBugseeColor?, string?>(value, null));
        }

        /// <summary>
        /// Android: Message date text color in Feedback UI
        /// </summary>
        /// <value>The color of the date text.</value>
        public IBugseeColor DateTextColor
        {
            get => g(BugseeAppearanceProperties.FeedbackDateTextColor).Item1;
            set => s(BugseeAppearanceProperties.FeedbackDateTextColor, Tuple.Create<IBugseeColor?, string?>(value, null));
        }

        /// <summary>
        /// Android: Ask for email dialog "Skip" button text color in Feedback UI
        /// </summary>
        /// <value>The color of the email skip text.</value>
        public IBugseeColor EmailSkipTextColor
        {
            get => g(BugseeAppearanceProperties.FeedbackEmailSkipTextColor).Item1;
            set => s(BugseeAppearanceProperties.FeedbackEmailSkipTextColor, Tuple.Create<IBugseeColor?, string?>(value, null));
        }

        /// <summary>
        /// Android: Ask for email dialog "Skip" button background color in clicked state in Feedback UI
        /// </summary>
        /// <value>The color of the email skip background clicked.</value>
        public IBugseeColor EmailSkipBackgroundClickedColor
        {
            get => g(BugseeAppearanceProperties.FeedbackEmailSkipBackgroundClickedColor).Item1;
            set => s(BugseeAppearanceProperties.FeedbackEmailSkipBackgroundClickedColor, Tuple.Create<IBugseeColor?, string?>(value, null));
        }

        /// <summary>
        /// Android: Ask for email dialog "Continue" button background color in clicked state in Feedback UI
        /// </summary>
        /// <value>The color of the email continue clicked.</value>
        public IBugseeColor EmailContinueClickedColor
        {
            get => g(BugseeAppearanceProperties.FeedbackEmailContinueClickedColor).Item1;
            set => s(BugseeAppearanceProperties.FeedbackEmailContinueClickedColor, Tuple.Create<IBugseeColor?, string?>(value, null));
        }

        /// <summary>
        /// Android: Input message hint text color in Feedback UI
        /// </summary>
        /// <value>The color of the input text hint.</value>
        public IBugseeColor InputTextHintColor
        {
            get => g(BugseeAppearanceProperties.FeedbackInputTextHintColor).Item1;
            set => s(BugseeAppearanceProperties.FeedbackInputTextHintColor, Tuple.Create<IBugseeColor?, string?>(value, null));
        }

        /// <summary>
        /// Android: Color of delimiter between message list and EditText for new message inputting in Feedback UI
        /// </summary>
        /// <value>The color of the bottom delimiter.</value>
        public IBugseeColor BottomDelimiterColor
        {
            get => g(BugseeAppearanceProperties.FeedbackBottomDelimiterColor).Item1;
            set => s(BugseeAppearanceProperties.FeedbackBottomDelimiterColor, Tuple.Create<IBugseeColor?, string?>(value, null));
        }

        /// <summary>
        /// Android: Background color of a bar in Feedback UI, which indicates loading state and shows error information if any
        /// </summary>
        /// <value>The color of the loading bar background.</value>
        public IBugseeColor LoadingBarBackgroundColor
        {
            get => g(BugseeAppearanceProperties.FeedbackLoadingBarBackgroundColor).Item1;
            set => s(BugseeAppearanceProperties.FeedbackLoadingBarBackgroundColor, Tuple.Create<IBugseeColor?, string?>(value, null));
        }

        /// <summary>
        /// Android: Text color in a bar, which indicates loading state in Feedback UI
        /// </summary>
        /// <value>The color of the loading text.</value>
        public IBugseeColor LoadingTextColor
        {
            get => g(BugseeAppearanceProperties.FeedbackLoadingTextColor).Item1;
            set => s(BugseeAppearanceProperties.FeedbackLoadingTextColor, Tuple.Create<IBugseeColor?, string?>(value, null));
        }

        /// <summary>
        /// Android: Error description text color in Feedback UI
        /// </summary>
        /// <value>The color of the error text.</value>
        public IBugseeColor ErrorTextColor
        {
            get => g(BugseeAppearanceProperties.FeedbackErrorTextColor).Item1;
            set => s(BugseeAppearanceProperties.FeedbackErrorTextColor, Tuple.Create<IBugseeColor?, string?>(value, null));
        }

        /// <summary>
        /// Android: Background color of a bar in Feedback UI, which indicates that app version has changed
        /// </summary>
        /// <value>The color of the version changed background.</value>
        public IBugseeColor VersionChangedBackgroundColor
        {
            get => g(BugseeAppearanceProperties.FeedbackVersionChangedBackgroundColor).Item1;
            set => s(BugseeAppearanceProperties.FeedbackVersionChangedBackgroundColor, Tuple.Create<IBugseeColor?, string?>(value, null));
        }

        /// <summary>
        /// Android: Text color in a bar in Feedback UI, which indicates that app version has changed
        /// </summary>
        /// <value>The color of the feedback version changed text.</value>
        public IBugseeColor FeedbackVersionChangedTextColor
        {
            get => g(BugseeAppearanceProperties.FeedbackVersionChangedTextColor).Item1;
            set => s(BugseeAppearanceProperties.FeedbackVersionChangedTextColor, Tuple.Create<IBugseeColor?, string?>(value, null));
        }

        #endregion
    }
}
