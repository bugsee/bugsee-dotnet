using BugseePlayground.Session;

namespace BugseePlayground.Ui;

/// <summary>
/// "Bugsee not launched" strip for the top of every tab. It watches the session itself, so it is just <c>&lt;ui:NotLaunchedBanner/&gt;</c> in XAML.
/// Actions still call the API while it shows; most are documented no-ops until Bugsee is launched.
/// </summary>
public class NotLaunchedBanner : Banner
{
    public NotLaunchedBanner()
    {
        Kind = BannerKind.Warning;
        ActionText = "Open Setup";
        ActionClicked += async (_, _) => await OpenSetupAsync();
        var session = SessionService.Current;
        if (session != null)
        {
            Update(session);
            session.Changed += (_, _) => Update(session);
        }
    }

    private void Update(SessionService session) =>
        Text = session.IsLaunched ? null : $"Bugsee not launched (status: {session.Status}). Calls on this page may do nothing until you launch it from Setup.";

    private static async Task OpenSetupAsync()
    {
        if (Application.Current is App app)
        {
            await app.ShowSetupAsync();
        }
    }
}
