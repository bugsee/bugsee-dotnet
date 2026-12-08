using Bugsee.Playground.Core;
using BugseePlayground.Session;

namespace BugseePlayground.Ui;

/// <summary>
/// "Known issue" chip for a call that misbehaves on one platform; tapping opens the upstream issue. It hides itself on the other platform, so
/// <see cref="ActionButton"/> can always add it when the descriptor has a known issue.
/// </summary>
public class KnownIssueBadge : ContentView
{
    public KnownIssueBadge(KnownIssue issue)
    {
        var applies = issue.Platform == KnownIssuePlatform.Any ||
            (issue.Platform == KnownIssuePlatform.Ios) == (AppPlatform.Current == PlaygroundPlatform.Ios);
        IsVisible = applies;
        var label = Theme.Text("Known issue: " + issue.Title, size: 12);
        label.TextDecorations = TextDecorations.Underline;
        var chip = new Border
        {
            Content = label,
            Padding = new Thickness(8, 4),
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 6 },
            BackgroundColor = Color.FromArgb("#33F2B01E"),
            StrokeThickness = 0,
        };
        var tap = new TapGestureRecognizer();
        tap.Tapped += async (_, _) =>
        {
            try
            {
                await Launcher.OpenAsync(issue.Url);
            }
            catch (Exception)
            {
                // no browser available (a bare emulator): the URL is in the label's accessibility text
            }
        };
        chip.GestureRecognizers.Add(tap);
        SemanticProperties.SetDescription(chip, "Known issue " + issue.Title + ", opens " + issue.Url);
        Content = chip;
        HorizontalOptions = LayoutOptions.Start;
    }
}
