using BugseePlugin;

namespace BugseePlugin.Internal.Facade.Appearance
{
    internal sealed class ReportAppearance : IBugseeReportAppearance
    {
        public static ReportAppearance Instance { get; } = new ReportAppearance();

        public BugseeColor? ActionBarButtonBackgroundClickedColor { get => AppearanceAccess.GetColor(AppearanceArea.Report, nameof(ActionBarButtonBackgroundClickedColor)); set => AppearanceAccess.SetColor(AppearanceArea.Report, nameof(ActionBarButtonBackgroundClickedColor), value); }

        public BugseeColor? ActionBarColor { get => AppearanceAccess.GetColor(AppearanceArea.Report, nameof(ActionBarColor)); set => AppearanceAccess.SetColor(AppearanceArea.Report, nameof(ActionBarColor), value); }

        public BugseeColor? ActionBarTextColor { get => AppearanceAccess.GetColor(AppearanceArea.Report, nameof(ActionBarTextColor)); set => AppearanceAccess.SetColor(AppearanceArea.Report, nameof(ActionBarTextColor), value); }

        public BugseeColor? BackgroundColor { get => AppearanceAccess.GetColor(AppearanceArea.Report, nameof(BackgroundColor)); set => AppearanceAccess.SetColor(AppearanceArea.Report, nameof(BackgroundColor), value); }

        public BugseeColor? CellBackgroundColor { get => AppearanceAccess.GetColor(AppearanceArea.Report, nameof(CellBackgroundColor)); set => AppearanceAccess.SetColor(AppearanceArea.Report, nameof(CellBackgroundColor), value); }

        public BugseeColor? CloseButtonColor { get => AppearanceAccess.GetColor(AppearanceArea.Report, nameof(CloseButtonColor)); set => AppearanceAccess.SetColor(AppearanceArea.Report, nameof(CloseButtonColor), value); }

        public BugseeColor? EditTextBackgroundColor { get => AppearanceAccess.GetColor(AppearanceArea.Report, nameof(EditTextBackgroundColor)); set => AppearanceAccess.SetColor(AppearanceArea.Report, nameof(EditTextBackgroundColor), value); }

        public BugseeColor? HintColor { get => AppearanceAccess.GetColor(AppearanceArea.Report, nameof(HintColor)); set => AppearanceAccess.SetColor(AppearanceArea.Report, nameof(HintColor), value); }

        public BugseeColor? NavigationBarColor { get => AppearanceAccess.GetColor(AppearanceArea.Report, nameof(NavigationBarColor)); set => AppearanceAccess.SetColor(AppearanceArea.Report, nameof(NavigationBarColor), value); }

        public BugseeColor? PlaceholderColor { get => AppearanceAccess.GetColor(AppearanceArea.Report, nameof(PlaceholderColor)); set => AppearanceAccess.SetColor(AppearanceArea.Report, nameof(PlaceholderColor), value); }

        public BugseeColor? SendButtonColor { get => AppearanceAccess.GetColor(AppearanceArea.Report, nameof(SendButtonColor)); set => AppearanceAccess.SetColor(AppearanceArea.Report, nameof(SendButtonColor), value); }

        public BugseeColor? SeverityLabelActiveColor { get => AppearanceAccess.GetColor(AppearanceArea.Report, nameof(SeverityLabelActiveColor)); set => AppearanceAccess.SetColor(AppearanceArea.Report, nameof(SeverityLabelActiveColor), value); }

        public BugseeColor? TextColor { get => AppearanceAccess.GetColor(AppearanceArea.Report, nameof(TextColor)); set => AppearanceAccess.SetColor(AppearanceArea.Report, nameof(TextColor), value); }

        public BugseeColor? VersionColor { get => AppearanceAccess.GetColor(AppearanceArea.Report, nameof(VersionColor)); set => AppearanceAccess.SetColor(AppearanceArea.Report, nameof(VersionColor), value); }

        public string? SummaryPlaceholder { get => AppearanceAccess.GetString(AppearanceArea.Report, nameof(SummaryPlaceholder)); set => AppearanceAccess.SetString(AppearanceArea.Report, nameof(SummaryPlaceholder), value); }

        public string? DescriptionPlaceholder { get => AppearanceAccess.GetString(AppearanceArea.Report, nameof(DescriptionPlaceholder)); set => AppearanceAccess.SetString(AppearanceArea.Report, nameof(DescriptionPlaceholder), value); }

        public string? LabelsPlaceholder { get => AppearanceAccess.GetString(AppearanceArea.Report, nameof(LabelsPlaceholder)); set => AppearanceAccess.SetString(AppearanceArea.Report, nameof(LabelsPlaceholder), value); }

        public string? EmailPlaceholder { get => AppearanceAccess.GetString(AppearanceArea.Report, nameof(EmailPlaceholder)); set => AppearanceAccess.SetString(AppearanceArea.Report, nameof(EmailPlaceholder), value); }
    }
}
