using System;
using BugseePlugin.Appearance;
using NativeBugsee = BugseePlugin.iOS.Bindings.Bugsee;

namespace BugseePlugin.Internals
{
    internal sealed partial class AppearancePropertiesManager
    {
        private static Tuple<IBugseeColor, string?> GetOrSetPropertyPlatform(BugseeAppearanceProperties prop, Tuple<IBugseeColor?, string?>? value)
        {
            bool isSetOperation = value != null;
            var colorToSet = value?.Item1 != null ? Utils.ToUiColor(value.Item1) : null;
            var stringToSet = value?.Item2 != null ? new Foundation.NSString(value.Item2) : null;
            IBugseeColor colorToGet = BugseeColor.Empty;
            string? stringToGet = null;

            switch (prop)
            {
                case BugseeAppearanceProperties.ReportVersionColor:
                    if (isSetOperation)
                        if (colorToSet != null)
                            NativeBugsee.Appearance.ReportVersionColor = colorToSet;
                    else
                        colorToGet = Utils.FromUiColor(NativeBugsee.Appearance.ReportVersionColor);
                    break;
                case BugseeAppearanceProperties.ReportTextColor:
                    if (isSetOperation)
                        if (colorToSet != null)
                            NativeBugsee.Appearance.ReportTextColor = colorToSet;
                    else
                        colorToGet = Utils.FromUiColor(NativeBugsee.Appearance.ReportTextColor);
                    break;
                case BugseeAppearanceProperties.ReportBackgroundColor:
                    if (isSetOperation)
                        if (colorToSet != null)
                            NativeBugsee.Appearance.ReportBackgroundColor = colorToSet;
                    else
                        colorToGet = Utils.FromUiColor(NativeBugsee.Appearance.ReportBackgroundColor);
                    break;
                case BugseeAppearanceProperties.FeedbackBackgroundColor:
                    if (isSetOperation)
                        if (colorToSet != null)
                            NativeBugsee.Appearance.FeedbackBackgroundColor = colorToSet;
                    else
                        colorToGet = Utils.FromUiColor(NativeBugsee.Appearance.FeedbackBackgroundColor);
                    break;
                case BugseeAppearanceProperties.FeedbackIncomingBubbleColor:
                    if (isSetOperation)
                        if (colorToSet != null)
                            NativeBugsee.Appearance.FeedbackIncomingBubbleColor = colorToSet;
                    else
                        colorToGet = Utils.FromUiColor(NativeBugsee.Appearance.FeedbackIncomingBubbleColor);
                    break;
                case BugseeAppearanceProperties.FeedbackOutgoingBubbleColor:
                    if (isSetOperation)
                        if (colorToSet != null)
                            NativeBugsee.Appearance.FeedbackOutgoingBubbleColor = colorToSet;
                    else
                        colorToGet = Utils.FromUiColor(NativeBugsee.Appearance.FeedbackOutgoingBubbleColor);
                    break;
                case BugseeAppearanceProperties.FeedbackIncomingTextColor:
                    if (isSetOperation)
                        if (colorToSet != null)
                            NativeBugsee.Appearance.FeedbackIncomingTextColor = colorToSet;
                    else
                        colorToGet = Utils.FromUiColor(NativeBugsee.Appearance.FeedbackIncomingTextColor);
                    break;
                case BugseeAppearanceProperties.FeedbackOutgoingTextColor:
                    if (isSetOperation)
                        if (colorToSet != null)
                            NativeBugsee.Appearance.FeedbackOutgoingTextColor = colorToSet;
                    else
                        colorToGet = Utils.FromUiColor(NativeBugsee.Appearance.FeedbackOutgoingTextColor);
                    break;
                case BugseeAppearanceProperties.FeedbackTitleTextColor:
                    if (isSetOperation)
                        if (colorToSet != null)
                            NativeBugsee.Appearance.FeedbackTitleTextColor = colorToSet;
                    else
                        colorToGet = Utils.FromUiColor(NativeBugsee.Appearance.FeedbackTitleTextColor);
                    break;
                case BugseeAppearanceProperties.FeedbackEmailBackgroundColor:
                    if (isSetOperation)
                        if (colorToSet != null)
                            NativeBugsee.Appearance.FeedbackEmailBackgroundColor = colorToSet;
                    else
                        colorToGet = Utils.FromUiColor(NativeBugsee.Appearance.FeedbackEmailBackgroundColor);
                    break;
                case BugseeAppearanceProperties.FeedbackEmailContinueNotActiveColor:
                    if (isSetOperation)
                        if (colorToSet != null)
                            NativeBugsee.Appearance.FeedbackEmailContinueNotActiveColor = colorToSet;
                    else
                        colorToGet = Utils.FromUiColor(NativeBugsee.Appearance.FeedbackEmailContinueNotActiveColor);
                    break;
                case BugseeAppearanceProperties.FeedbackEmailContinueActiveColor:
                    if (isSetOperation)
                        if (colorToSet != null)
                            NativeBugsee.Appearance.FeedbackEmailContinueActiveColor = colorToSet;
                    else
                        colorToGet = Utils.FromUiColor(NativeBugsee.Appearance.FeedbackEmailContinueActiveColor);
                    break;
                case BugseeAppearanceProperties.FeedbackInputTextColor:
                    if (isSetOperation)
                        if (colorToSet != null)
                            NativeBugsee.Appearance.FeedbackInputTextColor = colorToSet;
                    else
                        colorToGet = Utils.FromUiColor(NativeBugsee.Appearance.FeedbackInputTextColor);
                    break;
                case BugseeAppearanceProperties.ReportCellBackgroundColor:
                    if (isSetOperation)
                        if (colorToSet != null)
                            NativeBugsee.Appearance.ReportCellBackgroundColor = colorToSet;
                    else
                        colorToGet = Utils.FromUiColor(NativeBugsee.Appearance.ReportCellBackgroundColor);
                    break;
                case BugseeAppearanceProperties.ReportSendButtonColor:
                    if (isSetOperation)
                        if (colorToSet != null)
                            NativeBugsee.Appearance.ReportSendButtonColor = colorToSet;
                    else
                        colorToGet = Utils.FromUiColor(NativeBugsee.Appearance.ReportSendButtonColor);
                    break;
                case BugseeAppearanceProperties.ReportPlaceholderColor:
                    if (isSetOperation)
                        if (colorToSet != null)
                            NativeBugsee.Appearance.ReportPlaceholderColor = colorToSet;
                    else
                        colorToGet = Utils.FromUiColor(NativeBugsee.Appearance.ReportPlaceholderColor);
                    break;
                case BugseeAppearanceProperties.ReportNavigationBarColor:
                    if (isSetOperation)
                        if (colorToSet != null)
                            NativeBugsee.Appearance.ReportNavigationBarColor = colorToSet;
                    else
                        colorToGet = Utils.FromUiColor(NativeBugsee.Appearance.ReportNavigationBarColor);
                    break;
                case BugseeAppearanceProperties.ReportCloseButtonColor:
                    if (isSetOperation)
                        if (colorToSet != null)
                            NativeBugsee.Appearance.ReportCloseButtonColor = colorToSet;
                    else
                        colorToGet = Utils.FromUiColor(NativeBugsee.Appearance.ReportCloseButtonColor);
                    break;
                case BugseeAppearanceProperties.FeedbackBarsColor:
                    if (isSetOperation)
                        if (colorToSet != null)
                            NativeBugsee.Appearance.FeedbackBarsColor = colorToSet;
                    else
                        colorToGet = Utils.FromUiColor(NativeBugsee.Appearance.FeedbackBarsColor);
                    break;
                case BugseeAppearanceProperties.FeedbackEmailSkipColor:
                    if (isSetOperation)
                        if (colorToSet != null)
                            NativeBugsee.Appearance.FeedbackEmailSkipColor = colorToSet;
                    else
                        colorToGet = Utils.FromUiColor(NativeBugsee.Appearance.FeedbackEmailSkipColor);
                    break;
                case BugseeAppearanceProperties.FeedbackCloseButtonColor:
                    if (isSetOperation)
                        if (colorToSet != null)
                            NativeBugsee.Appearance.FeedbackCloseButtonColor = colorToSet;
                    else
                        colorToGet = Utils.FromUiColor(NativeBugsee.Appearance.FeedbackCloseButtonColor);
                    break;
                case BugseeAppearanceProperties.FeedbackNavigationBarColor:
                    if (isSetOperation)
                        if (colorToSet != null)
                            NativeBugsee.Appearance.FeedbackNavigationBarColor = colorToSet;
                    else
                        colorToGet = Utils.FromUiColor(NativeBugsee.Appearance.FeedbackNavigationBarColor);
                    break;
            }

            switch (prop)
            {
                case BugseeAppearanceProperties.ReportSummaryPlaceholder:
                    if (isSetOperation)
                        if (stringToSet != null)
                            NativeBugsee.Appearance.ReportSummaryPlaceholder = stringToSet;
                    else
                        stringToGet = NativeBugsee.Appearance.ReportSummaryPlaceholder?.ToString();
                    break;
                case BugseeAppearanceProperties.ReportDescriptionPlaceholder:
                    if (isSetOperation)
                        if (stringToSet != null)
                            NativeBugsee.Appearance.ReportDescriptionPlaceholder = stringToSet;
                    else
                        stringToGet = NativeBugsee.Appearance.ReportDescriptionPlaceholder?.ToString();
                    break;
                case BugseeAppearanceProperties.ReportLabelsPlaceholder:
                    if (isSetOperation)
                        if (stringToSet != null)
                            NativeBugsee.Appearance.ReportLabelsPlaceholder = stringToSet;
                    else
                        stringToGet = NativeBugsee.Appearance.ReportLabelsPlaceholder?.ToString();
                    break;
                case BugseeAppearanceProperties.ReportEmailPlaceholder:
                    if (isSetOperation)
                        if (stringToSet != null)
                            NativeBugsee.Appearance.ReportEmailPlaceholder = stringToSet;
                    else
                        stringToGet = NativeBugsee.Appearance.ReportEmailPlaceholder?.ToString();
                    break;
                default:
                    break;
            }
            

            return Tuple.Create<IBugseeColor, string?>(colorToGet, stringToGet);
        }
    }
}
