using System;
using BugseePlugin.Internals;

namespace BugseePlugin.Internals
{
    internal sealed class BugseeReportAppearance : AppearanceBase, IBugseeReportAppearance
    {
        private BugseeAppearance baseAppearance;

        internal BugseeReportAppearance(
            BugseeAppearance baseAppearance,
            Func<BugseeAppearanceProperties, Tuple<IBugseeColor?, string?>?, Tuple<IBugseeColor, string?>> getSetHandler
            ) : base(getSetHandler)
        {
            this.baseAppearance = baseAppearance;
        }


        #region Common

        /// <summary>
        /// Color of the label with version number in Report UI
        /// </summary>
        /// <value>The color of the version.</value>
        public IBugseeColor VersionColor
        {
            get => g(BugseeAppearanceProperties.ReportVersionColor).Item1;
            set => s(BugseeAppearanceProperties.ReportVersionColor, Tuple.Create<IBugseeColor?, string?>(value, null));
        }

        /// <summary>
        /// Color of the text displayed in Report UI
        /// </summary>
        /// <value>The color of the text.</value>
        public IBugseeColor TextColor
        {
            get => g(BugseeAppearanceProperties.ReportTextColor).Item1;
            set => s(BugseeAppearanceProperties.ReportTextColor, Tuple.Create<IBugseeColor?, string?>(value, null));
        }

        /// <summary>
        /// Background color of the Report UI
        /// </summary>
        /// <value>The color of the background.</value>
        public IBugseeColor BackgroundColor
        {
            get => g(BugseeAppearanceProperties.ReportBackgroundColor).Item1;
            set => s(BugseeAppearanceProperties.ReportBackgroundColor, Tuple.Create<IBugseeColor?, string?>(value, null));
        }

        #endregion

        #region iOS

        /// <summary>
        /// iOS: UITableView cells background color
        /// </summary>
        /// <value>The color of the cell background.</value>
        public IBugseeColor CellBackgroundColor
        {
            get => g(BugseeAppearanceProperties.ReportCellBackgroundColor).Item1;
            set => s(BugseeAppearanceProperties.ReportCellBackgroundColor, Tuple.Create<IBugseeColor?, string?>(value, null));
        }

        /// <summary>
        /// iOS: Send UIButton text color
        /// </summary>
        /// <value>The color of the send button.</value>
        public IBugseeColor SendButtonColor
        {
            get => g(BugseeAppearanceProperties.ReportSendButtonColor).Item1;
            set => s(BugseeAppearanceProperties.ReportSendButtonColor, Tuple.Create<IBugseeColor?, string?>(value, null));
        }

        /// <summary>
        /// iOS: UIInputFields placeholder color
        /// </summary>
        /// <value>The color of the placeholder.</value>
        public IBugseeColor PlaceholderColor
        {
            get => g(BugseeAppearanceProperties.ReportPlaceholderColor).Item1;
            set => s(BugseeAppearanceProperties.ReportPlaceholderColor, Tuple.Create<IBugseeColor?, string?>(value, null));
        }

        /// <summary>
        /// iOS: UINavigation bar background color
        /// </summary>
        /// <value>The color of the navigation bar.</value>
        public IBugseeColor NavigationBarColor
        {
            get => g(BugseeAppearanceProperties.ReportNavigationBarColor).Item1;
            set => s(BugseeAppearanceProperties.ReportNavigationBarColor, Tuple.Create<IBugseeColor?, string?>(value, null));
        }

        /// <summary>
        /// Close UIButton color
        /// </summary>
        /// <value>The color of the close button.</value>
        public IBugseeColor CloseButtonColor
        {
            get => g(BugseeAppearanceProperties.ReportCloseButtonColor).Item1;
            set => s(BugseeAppearanceProperties.ReportCloseButtonColor, Tuple.Create<IBugseeColor?, string?>(value, null));
        }

        #endregion

        #region Android

        /// <summary>
        /// Android: Action bar background color in Report UI
        /// </summary>
        /// <value>The color of the action bar.</value>
        public IBugseeColor ActionBarColor
        {
            get => g(BugseeAppearanceProperties.ReportActionBarColor).Item1;
            set => s(BugseeAppearanceProperties.ReportActionBarColor, Tuple.Create<IBugseeColor?, string?>(value, null));
        }

        /// <summary>
        /// Android: Action bar buttons text color in Report UI
        /// </summary>
        /// <value>The color of the action bar text.</value>
        public IBugseeColor ActionBarTextColor
        {
            get => g(BugseeAppearanceProperties.ReportActionBarTextColor).Item1;
            set => s(BugseeAppearanceProperties.ReportActionBarTextColor, Tuple.Create<IBugseeColor?, string?>(value, null));
        }

        /// <summary>
        /// Android: Action bar buttons background color in clicked state in Report UI
        /// </summary>
        /// <value>The color of the action bar button background clicked.</value>
        public IBugseeColor ActionBarButtonBackgroundClickedColor
        {
            get => g(BugseeAppearanceProperties.ReportActionBarButtonBackgroundClickedColor).Item1;
            set => s(BugseeAppearanceProperties.ReportActionBarButtonBackgroundClickedColor, Tuple.Create<IBugseeColor?, string?>(value, null));
        }

        /// <summary>
        /// Android: EditTexts background color in Report UI
        /// </summary>
        /// <value>The color of the edit text background.</value>
        public IBugseeColor EditTextBackgroundColor
        {
            get => g(BugseeAppearanceProperties.ReportEditTextBackgroundColor).Item1;
            set => s(BugseeAppearanceProperties.ReportEditTextBackgroundColor, Tuple.Create<IBugseeColor?, string?>(value, null));
        }

        /// <summary>
        /// Android: EditTexts hint text color in Report UI
        /// </summary>
        /// <value>The color of the hint.</value>
        public IBugseeColor HintColor
        {
            get => g(BugseeAppearanceProperties.ReportHintColor).Item1;
            set => s(BugseeAppearanceProperties.ReportHintColor, Tuple.Create<IBugseeColor?, string?>(value, null));
        }

        /// <summary>
        /// Android: Issue severity label text color in active state in Report UI
        /// </summary>
        /// <value>The color of the severity label active.</value>
        public IBugseeColor SeverityLabelActiveColor
        {
            get => g(BugseeAppearanceProperties.ReportSeverityLabelActiveColor).Item1;
            set => s(BugseeAppearanceProperties.ReportSeverityLabelActiveColor, Tuple.Create<IBugseeColor?, string?>(value, null));
        }

        /// <summary>
        /// 
        /// </summary>
        public string? SummaryPlaceholder {
            get => g(BugseeAppearanceProperties.ReportSummaryPlaceholder).Item2;
            set => s(BugseeAppearanceProperties.ReportSummaryPlaceholder, Tuple.Create<IBugseeColor?, string?>(null, value));
        }

        /// <summary>
        /// 
        /// </summary>
        public string? DescriptionPlaceholder {
            get => g(BugseeAppearanceProperties.ReportDescriptionPlaceholder).Item2;
            set => s(BugseeAppearanceProperties.ReportDescriptionPlaceholder, Tuple.Create<IBugseeColor?, string?>(null, value));
        }

        /// <summary>
        /// 
        /// </summary>
        public string? LabelsPlaceholder {
            get => g(BugseeAppearanceProperties.ReportLabelsPlaceholder).Item2;
            set => s(BugseeAppearanceProperties.ReportLabelsPlaceholder, Tuple.Create<IBugseeColor?, string?>(null, value));
        }

        /// <summary>
        /// 
        /// </summary>
        public string? EmailPlaceholder {
            get => g(BugseeAppearanceProperties.ReportEmailPlaceholder).Item2;
            set => s(BugseeAppearanceProperties.ReportEmailPlaceholder, Tuple.Create<IBugseeColor?, string?>(null, value));
        }

        #endregion
    }
}
