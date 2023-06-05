using System;
using System.Reflection.Emit;
using BugseePlugin.Appearance;
using NativeBugsee = Com.Bugsee.Library.Bugsee;

namespace BugseePlugin.Internals
{
    internal sealed partial class AppearancePropertiesManager
    {
        private static Tuple<IBugseeColor, string?> GetOrSetPropertyPlatform(BugseeAppearanceProperties prop, Tuple<IBugseeColor?, string?>? value)
        {
            bool isSetOperation = value != null;
            var colorToSet = value?.Item1 != null ? new Java.Lang.Integer(value.Item1.ToArgb()) : null;
            var stringToSet = value?.Item2 != null ? value.Item2 : null;
            IBugseeColor colorToGet = BugseeColor.Empty;
            string? stringToGet = null;

            if (NativeBugsee.Appearance != null)
            {
                switch (prop)
                {
                    case BugseeAppearanceProperties.ReportVersionColor:
                        if (colorToSet != null)
                            NativeBugsee.Appearance.ReportVersionColor = colorToSet;
                        else
                            colorToGet = Utils.ToBugseeColor(NativeBugsee.Appearance.ReportVersionColor);
                        break;
                    case BugseeAppearanceProperties.ReportTextColor:
                        if (colorToSet != null)
                            NativeBugsee.Appearance.ReportTextColor = colorToSet;
                        else
                            colorToGet = Utils.ToBugseeColor(NativeBugsee.Appearance.ReportTextColor);
                        break;
                    case BugseeAppearanceProperties.ReportBackgroundColor:
                        if (colorToSet != null)
                            NativeBugsee.Appearance.ReportBackgroundColor = colorToSet;
                        else
                            colorToGet = Utils.ToBugseeColor(NativeBugsee.Appearance.ReportBackgroundColor);
                        break;
                    case BugseeAppearanceProperties.ReportActionBarColor:
                        if (colorToSet != null)
                            NativeBugsee.Appearance.ReportActionBarColor = colorToSet;
                        else
                            colorToGet = Utils.ToBugseeColor(NativeBugsee.Appearance.ReportActionBarColor);
                        break;
                    case BugseeAppearanceProperties.ReportActionBarTextColor:
                        if (colorToSet != null)
                            NativeBugsee.Appearance.ReportActionBarTextColor = colorToSet;
                        else
                            colorToGet = Utils.ToBugseeColor(NativeBugsee.Appearance.ReportActionBarTextColor);
                        break;
                    case BugseeAppearanceProperties.ReportActionBarButtonBackgroundClickedColor:
                        if (colorToSet != null)
                            NativeBugsee.Appearance.ReportActionBarButtonBackgroundClickedColor = colorToSet;
                        else
                            colorToGet = Utils.ToBugseeColor(NativeBugsee.Appearance.ReportActionBarButtonBackgroundClickedColor);
                        break;
                    case BugseeAppearanceProperties.ReportEditTextBackgroundColor:
                        if (colorToSet != null)
                            NativeBugsee.Appearance.ReportEditTextBackgroundColor = colorToSet;
                        else
                            colorToGet = Utils.ToBugseeColor(NativeBugsee.Appearance.ReportEditTextBackgroundColor);
                        break;
                    case BugseeAppearanceProperties.ReportHintColor:
                        if (colorToSet != null)
                            NativeBugsee.Appearance.ReportHintColor = colorToSet;
                        else
                            colorToGet = Utils.ToBugseeColor(NativeBugsee.Appearance.ReportHintColor);
                        break;
                    case BugseeAppearanceProperties.ReportSeverityLabelActiveColor:
                        if (colorToSet != null)
                            NativeBugsee.Appearance.ReportSeverityLabelActiveColor = colorToSet;
                        else
                            colorToGet = Utils.ToBugseeColor(NativeBugsee.Appearance.ReportSeverityLabelActiveColor);
                        break;
                    case BugseeAppearanceProperties.FeedbackBackgroundColor:
                        if (colorToSet != null)
                            NativeBugsee.Appearance.FeedbackBackgroundColor = colorToSet;
                        else
                            colorToGet = Utils.ToBugseeColor(NativeBugsee.Appearance.FeedbackBackgroundColor);
                        break;
                    case BugseeAppearanceProperties.FeedbackIncomingBubbleColor:
                        if (colorToSet != null)
                            NativeBugsee.Appearance.FeedbackIncomingBubbleColor = colorToSet;
                        else
                            colorToGet = Utils.ToBugseeColor(NativeBugsee.Appearance.FeedbackIncomingBubbleColor);
                        break;
                    case BugseeAppearanceProperties.FeedbackOutgoingBubbleColor:
                        if (colorToSet != null)
                            NativeBugsee.Appearance.FeedbackOutgoingBubbleColor = colorToSet;
                        else
                            colorToGet = Utils.ToBugseeColor(NativeBugsee.Appearance.FeedbackOutgoingBubbleColor);
                        break;
                    case BugseeAppearanceProperties.FeedbackIncomingTextColor:
                        if (colorToSet != null)
                            NativeBugsee.Appearance.FeedbackIncomingTextColor = colorToSet;
                        else
                            colorToGet = Utils.ToBugseeColor(NativeBugsee.Appearance.FeedbackIncomingTextColor);
                        break;
                    case BugseeAppearanceProperties.FeedbackOutgoingTextColor:
                        if (colorToSet != null)
                            NativeBugsee.Appearance.FeedbackOutgoingTextColor = colorToSet;
                        else
                            colorToGet = Utils.ToBugseeColor(NativeBugsee.Appearance.FeedbackOutgoingTextColor);
                        break;
                    case BugseeAppearanceProperties.FeedbackTitleTextColor:
                        if (colorToSet != null)
                            NativeBugsee.Appearance.FeedbackTitleTextColor = colorToSet;
                        else
                            colorToGet = Utils.ToBugseeColor(NativeBugsee.Appearance.FeedbackTitleTextColor);
                        break;
                    case BugseeAppearanceProperties.FeedbackEmailBackgroundColor:
                        if (colorToSet != null)
                            NativeBugsee.Appearance.FeedbackEmailBackgroundColor = colorToSet;
                        else
                            colorToGet = Utils.ToBugseeColor(NativeBugsee.Appearance.FeedbackEmailBackgroundColor);
                        break;
                    case BugseeAppearanceProperties.FeedbackEmailContinueNotActiveColor:
                        if (colorToSet != null)
                            NativeBugsee.Appearance.FeedbackEmailContinueNotActiveColor = colorToSet;
                        else
                            colorToGet = Utils.ToBugseeColor(NativeBugsee.Appearance.FeedbackEmailContinueNotActiveColor);
                        break;
                    case BugseeAppearanceProperties.FeedbackEmailContinueActiveColor:
                        if (colorToSet != null)
                            NativeBugsee.Appearance.FeedbackEmailContinueActiveColor = colorToSet;
                        else
                            colorToGet = Utils.ToBugseeColor(NativeBugsee.Appearance.FeedbackEmailContinueActiveColor);
                        break;
                    case BugseeAppearanceProperties.FeedbackInputTextColor:
                        if (colorToSet != null)
                            NativeBugsee.Appearance.FeedbackInputTextColor = colorToSet;
                        else
                            colorToGet = Utils.ToBugseeColor(NativeBugsee.Appearance.FeedbackInputTextColor);
                        break;
                    case BugseeAppearanceProperties.FeedbackActionBarColor:
                        if (colorToSet != null)
                            NativeBugsee.Appearance.FeedbackActionBarColor = colorToSet;
                        else
                            colorToGet = Utils.ToBugseeColor(NativeBugsee.Appearance.FeedbackActionBarColor);
                        break;
                    case BugseeAppearanceProperties.FeedbackActionBarButtonBackgroundClickedColor:
                        if (colorToSet != null)
                            NativeBugsee.Appearance.FeedbackActionBarButtonBackgroundClickedColor = colorToSet;
                        else
                            colorToGet = Utils.ToBugseeColor(NativeBugsee.Appearance.FeedbackActionBarButtonBackgroundClickedColor);
                        break;
                    case BugseeAppearanceProperties.FeedbackDateTextColor:
                        if (colorToSet != null)
                            NativeBugsee.Appearance.FeedbackDateTextColor = colorToSet;
                        else
                            colorToGet = Utils.ToBugseeColor(NativeBugsee.Appearance.FeedbackDateTextColor);
                        break;
                    case BugseeAppearanceProperties.FeedbackEmailSkipTextColor:
                        if (colorToSet != null)
                            NativeBugsee.Appearance.FeedbackEmailSkipTextColor = colorToSet;
                        else
                            colorToGet = Utils.ToBugseeColor(NativeBugsee.Appearance.FeedbackEmailSkipTextColor);
                        break;
                    case BugseeAppearanceProperties.FeedbackEmailSkipBackgroundClickedColor:
                        if (colorToSet != null)
                            NativeBugsee.Appearance.FeedbackEmailSkipBackgroundClickedColor = colorToSet;
                        else
                            colorToGet = Utils.ToBugseeColor(NativeBugsee.Appearance.FeedbackEmailSkipBackgroundClickedColor);
                        break;
                    case BugseeAppearanceProperties.FeedbackEmailContinueClickedColor:
                        if (colorToSet != null)
                            NativeBugsee.Appearance.FeedbackEmailContinueClickedColor = colorToSet;
                        else
                            colorToGet = Utils.ToBugseeColor(NativeBugsee.Appearance.FeedbackEmailContinueClickedColor);
                        break;
                    case BugseeAppearanceProperties.FeedbackInputTextHintColor:
                        if (colorToSet != null)
                            NativeBugsee.Appearance.FeedbackInputTextHintColor = colorToSet;
                        else
                            colorToGet = Utils.ToBugseeColor(NativeBugsee.Appearance.FeedbackInputTextHintColor);
                        break;
                    case BugseeAppearanceProperties.FeedbackBottomDelimiterColor:
                        if (colorToSet != null)
                            NativeBugsee.Appearance.FeedbackBottomDelimiterColor = colorToSet;
                        else
                            colorToGet = Utils.ToBugseeColor(NativeBugsee.Appearance.FeedbackBottomDelimiterColor);
                        break;
                    case BugseeAppearanceProperties.FeedbackLoadingBarBackgroundColor:
                        if (colorToSet != null)
                            NativeBugsee.Appearance.FeedbackLoadingBarBackgroundColor = colorToSet;
                        else
                            colorToGet = Utils.ToBugseeColor(NativeBugsee.Appearance.FeedbackLoadingBarBackgroundColor);
                        break;
                    case BugseeAppearanceProperties.FeedbackLoadingTextColor:
                        if (colorToSet != null)
                            NativeBugsee.Appearance.FeedbackLoadingTextColor = colorToSet;
                        else
                            colorToGet = Utils.ToBugseeColor(NativeBugsee.Appearance.FeedbackLoadingTextColor);
                        break;
                    case BugseeAppearanceProperties.FeedbackErrorTextColor:
                        if (colorToSet != null)
                            NativeBugsee.Appearance.FeedbackErrorTextColor = colorToSet;
                        else
                            colorToGet = Utils.ToBugseeColor(NativeBugsee.Appearance.FeedbackErrorTextColor);
                        break;
                    case BugseeAppearanceProperties.FeedbackVersionChangedBackgroundColor:
                        if (colorToSet != null)
                            NativeBugsee.Appearance.FeedbackVersionChangedBackgroundColor = colorToSet;
                        else
                            colorToGet = Utils.ToBugseeColor(NativeBugsee.Appearance.FeedbackVersionChangedBackgroundColor);
                        break;
                    case BugseeAppearanceProperties.FeedbackVersionChangedTextColor:
                        if (colorToSet != null)
                            NativeBugsee.Appearance.FeedbackVersionChangedTextColor = colorToSet;
                        else
                            colorToGet = Utils.ToBugseeColor(NativeBugsee.Appearance.FeedbackVersionChangedTextColor);
                        break;
                    case BugseeAppearanceProperties.ReportSummaryPlaceholder:
                        if (isSetOperation)
                            NativeBugsee.Appearance.ReportSummaryPlaceholder = stringToSet;
                        else
                            stringToGet = NativeBugsee.Appearance.ReportSummaryPlaceholder;
                        break;
                    case BugseeAppearanceProperties.ReportDescriptionPlaceholder:
                        if (isSetOperation)
                            NativeBugsee.Appearance.ReportDescriptionPlaceholder = stringToSet;
                        else
                            stringToGet = NativeBugsee.Appearance.ReportDescriptionPlaceholder;
                        break;
                    case BugseeAppearanceProperties.ReportLabelsPlaceholder:
                        if (isSetOperation)
                            NativeBugsee.Appearance.ReportLabelsPlaceholder = stringToSet;
                        else
                            stringToGet = NativeBugsee.Appearance.ReportLabelsPlaceholder;
                        break;
                    case BugseeAppearanceProperties.ReportEmailPlaceholder:
                        if (isSetOperation)
                            NativeBugsee.Appearance.ReportEmailPlaceholder = stringToSet;
                        else
                            stringToGet = NativeBugsee.Appearance.ReportEmailPlaceholder;
                        break;
                    default:
                        break;
                }
            }

            return Tuple.Create<IBugseeColor, string?>(colorToGet, stringToGet);
        }
    }
}
