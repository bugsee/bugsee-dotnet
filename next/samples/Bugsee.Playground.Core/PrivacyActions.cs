namespace Bugsee.Playground.Core;

/// <summary>Every action of the Privacy tab as a descriptor; the page attaches the calls.</summary>
public static class PrivacyActions
{
    public static IReadOnlyList<ActionDescriptor> All { get; } = new[]
    {
        new ActionDescriptor("privacy.blackout.start", "Start blackout", "Bugsee.StartBlackout()",
            "Video frames from now on are black; lifecycle shows BlackoutStarted; IsBlackout is True."),
        new ActionDescriptor("privacy.blackout.end", "End blackout", "Bugsee.EndBlackout()",
            "Video is visible again; lifecycle shows BlackoutEnded; IsBlackout is False."),
        new ActionDescriptor("privacy.blackout.is", "Query blackout", "Bugsee.IsBlackout",
            "-> True between Start and End, otherwise False."),
        new ActionDescriptor("privacy.secure.attached", "Toggle IsSecure on the card entry",
            "BugseeSecure.SetIsSecure(cardEntry, !BugseeSecure.GetIsSecure(cardEntry))",
            "-> the new value. The card entry is masked in the video while True, visible while False; the plain entry is always visible."),
        new ActionDescriptor("privacy.hierarchy.capture", "Capture view hierarchy",
            "Bugsee.CaptureViewHierarchy()",
            "A view-hierarchy capture is queued for the report. Secure entries appear as secure (no text); nothing is captured during a blackout. Compare in Reports."),
        new ActionDescriptor("privacy.rect.add", "Add secure rect over the target",
            "Bugsee.AddSecureRect(new BugseeSecureRect(x, y, w, h))  // the target's screen rectangle",
            "A black rectangle at the target's place in the video; the target turns red here; the count below goes up."),
        new ActionDescriptor("privacy.rect.remove", "Remove that secure rect", "Bugsee.RemoveSecureRect(rect)",
            "The region is visible again in the video; the target is no longer red."),
        new ActionDescriptor("privacy.rect.list", "List secure rects", "Bugsee.GetAllSecureRects()",
            "-> the registered rectangles, one line each; the count matches the adds."),
        new ActionDescriptor("privacy.rect.remove-all", "Clear all secure rects", "Bugsee.RemoveAllSecureRects()",
            "Count 0; the video is unmasked; the target is no longer red."),
        // Native overloads of BugseeSecureViews (Android: view, WebView, activity; iOS: UIView, WKWebView). The page attaches the platform call.
        new ActionDescriptor("privacy.secure.native-view", "Secure the plain entry (native view)",
            "BugseeSecureViews.AddSecureView(nativeEntryView)", "-> True. The plain entry is now black in the video."),
        new ActionDescriptor("privacy.secure.native-view.remove", "Unsecure the plain entry",
            "BugseeSecureViews.RemoveSecureView(nativeEntryView)", "-> True. The plain entry is visible in the video again."),
        new ActionDescriptor("privacy.secure.webview", "Secure the WebView",
            "BugseeSecureViews.AddSecureWebView(nativeWebView)", "-> True. The WebView content is masked in the video."),
        new ActionDescriptor("privacy.secure.activity", "Secure the whole activity (Android only)",
            "BugseeSecureViews.AddSecureActivity(typeof(MainActivity))", "-> True. The whole activity is masked in the video, in every tab."),
    };

    public static ActionDescriptor Get(string id) => All.Single(a => a.Id == id);
}
