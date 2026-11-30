// Old-style customer code for the appearance area (module P6). The names and the shape come from the previous SDK:
// Bugsee.Appearance.Report.TextColor = ..., Bugsee.Appearance.Feedback.IncomingBubbleColor = ..., placeholders as strings.
using BugseePlugin;

namespace MyApp
{
    internal static class AppearanceProbe
    {
        internal static void Run()
        {
            Bugsee.Appearance.Report.TextColor = BugseeColor.FromArgb(255, 20, 20, 20);
            Bugsee.Appearance.Report.BackgroundColor = BugseeColor.FromArgb(unchecked((int)0xFFFFFFFF));
            Bugsee.Appearance.Report.ActionBarColor = BugseeColor.FromArgb(255, 0, 90, 200);
            Bugsee.Appearance.Report.NavigationBarColor = BugseeColor.FromArgb(255, 0, 90, 200);
            Bugsee.Appearance.Report.SummaryPlaceholder = "What went wrong?";
            Bugsee.Appearance.Report.EmailPlaceholder = null;
            BugseeColor? read = Bugsee.Appearance.Report.TextColor;
            string? text = Bugsee.Appearance.Report.DescriptionPlaceholder;
            _ = (read, text);

            Bugsee.Appearance.Feedback.IncomingBubbleColor = BugseeColor.FromArgb(255, 230, 230, 230);
            Bugsee.Appearance.Feedback.OutgoingTextColor = BugseeColor.FromArgb(255, 255, 255, 255);
            Bugsee.Appearance.Feedback.ErrorTextColor = BugseeColor.FromArgb(255, 200, 0, 0);

            IBugseeAppearance viaInstance = Bugsee.GetInstance().Appearance;
            viaInstance.Report.VersionColor = null;

#pragma warning disable CS0618 // the old call still compiles; it is obsolete (no effect in Bugsee 7)
            Bugsee.SetKeyboardVisibility(true);
#pragma warning restore CS0618
        }
    }
}
