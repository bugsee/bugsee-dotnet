using Bugsee.Playground.Core;
using BugseePlayground.Privacy;
using BugseePlayground.Ui;
using BugseePlugin;
using BugseePlugin.Maui;
using BugseePlugin.Platforms;

namespace BugseePlayground;

// The app namespace is outside "Bugsee", but Bugsee.Playground.Core puts a namespace called Bugsee in scope; this alias (inside the namespace) wins over it.
using Bugsee = BugseePlugin.Bugsee;

public partial class PrivacyPage : ContentPage
{
    private static readonly ActionDescriptor BlackoutStart = new("privacy.blackout.start", "Start blackout", "Bugsee.StartBlackout()",
        "Video frames from now on are black; lifecycle shows BlackoutStarted; IsBlackout is True.");

    private static readonly ActionDescriptor BlackoutEnd = new("privacy.blackout.end", "End blackout", "Bugsee.EndBlackout()",
        "Video is visible again; lifecycle shows BlackoutEnded; IsBlackout is False.");

    private static readonly ActionDescriptor BlackoutIs = new("privacy.blackout.is", "Query blackout", "Bugsee.IsBlackout",
        "-> True between Start and End, otherwise False.");

    private static readonly ActionDescriptor SecureAttached = new("privacy.secure.attached", "Toggle IsSecure on the card entry",
        "BugseeSecure.SetIsSecure(cardEntry, !BugseeSecure.GetIsSecure(cardEntry))",
        "-> the new value. The card entry is masked in the video while True, visible while False; the plain entry is always visible.");

    private static readonly ActionDescriptor HierarchyCapture = new("privacy.hierarchy.capture", "Capture view hierarchy",
        "Bugsee.CaptureViewHierarchy()",
        "A view-hierarchy capture is queued for the report. Secure entries appear as secure (no text); nothing is captured during a blackout. Compare in Reports.");

    private static readonly ActionDescriptor RectAdd = new("privacy.rect.add", "Add secure rect over the target",
        "Bugsee.AddSecureRect(new BugseeSecureRect(x, y, w, h))  // the target's screen rectangle",
        "A black rectangle at the target's place in the video; the target turns red here; the count below goes up.");

    private static readonly ActionDescriptor RectRemove = new("privacy.rect.remove", "Remove that secure rect", "Bugsee.RemoveSecureRect(rect)",
        "The region is visible again in the video; the target is no longer red.");

    private static readonly ActionDescriptor RectList = new("privacy.rect.list", "List secure rects", "Bugsee.GetAllSecureRects()",
        "-> the registered rectangles, one line each; the count matches the adds.");

    private static readonly ActionDescriptor RectClear = new("privacy.rect.remove-all", "Clear all secure rects", "Bugsee.RemoveAllSecureRects()",
        "Count 0; the video is unmasked; the target is no longer red.");

    private readonly Border _target = new()
    {
        HeightRequest = 70,
        StrokeThickness = 2,
        Stroke = Colors.Gray,
        Content = new Label { Text = "rectangle target", HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center },
    };

    private BugseeSecureRect? _added;

    public PrivacyPage()
    {
        InitializeComponent();
        var log = Result.Log;

        BlackoutSection.Add(new ActionButton(BlackoutStart, log).Does(() => Bugsee.StartBlackout()));
        BlackoutSection.Add(new ActionButton(BlackoutEnd, log).Does(() => Bugsee.EndBlackout()));
        BlackoutSection.Add(new ActionButton(BlackoutIs, log).Returns(() => Bugsee.IsBlackout));
        BlackoutSection.Add(Theme.Text(
            "Blackout before launch: StartBlackout() called before Bugsee launches is not applied by the SDK, so the first frames of the video are not black. " +
            "Start it after the launch (tap Start here once launched, or from a Launched lifecycle event).", size: 12, muted: true));
        BlackoutSection.Add(new KnownIssueBadge(KnownIssues.Get("android-248")));

        var plain = new Entry { Placeholder = "plain text (visible)", Text = "visible text", AutomationId = "privacy.entry.plain" };
        var password = new Entry { Placeholder = "password (secure)", IsPassword = true, Text = "hunter2", AutomationId = "privacy.entry.password" };
        var card = new Entry { Placeholder = "card number (secure)", Keyboard = Keyboard.Numeric, Text = "4111 1111 1111 1111", AutomationId = "privacy.entry.card" };
        BugseeSecure.SetIsSecure(password, true);
        BugseeSecure.SetIsSecure(card, true);
        var wrapped = new Border
        {
            Padding = 8,
            Stroke = Colors.Gray,
            Content = new Label { Text = "A label inside a secure border (BugseeSecure.SetIsSecure(border, true))" },
        };
        BugseeSecure.SetIsSecure(wrapped, true);
        AttachedSection.Add(plain);
        AttachedSection.Add(password);
        AttachedSection.Add(card);
        AttachedSection.Add(wrapped);
        AttachedSection.Add(new ActionButton(SecureAttached, log).Returns(() =>
        {
            var now = !BugseeSecure.GetIsSecure(card);
            BugseeSecure.SetIsSecure(card, now);
            return now;
        }));

        AddNativeSection(log, plain);

        RectSection.Add(_target);
        RectSection.Add(new ActionButton(RectAdd, log).Does(() =>
        {
            var rect = ScreenRects.Of(_target) ?? throw new InvalidOperationException("The target is not rendered yet.");
            Bugsee.AddSecureRect(rect);
            _added = rect;
            Refresh();
            log.Add($"rect {rect.X},{rect.Y} {rect.Width}x{rect.Height}");
        }));
        RectSection.Add(new ActionButton(RectRemove, log).Does(() =>
        {
            if (_added != null)
            {
                Bugsee.RemoveSecureRect(_added);
                _added = null;
            }
            Refresh();
        }));
        RectSection.Add(new ActionButton(RectList, log).Returns(() =>
        {
            var all = Bugsee.GetAllSecureRects();
            foreach (var r in all)
            {
                log.Add($"  {r.X},{r.Y} {r.Width}x{r.Height}");
            }
            return all.Length;
        }));
        RectSection.Add(new ActionButton(RectClear, log).Does(() =>
        {
            Bugsee.RemoveAllSecureRects();
            _added = null;
            Refresh();
        }));

        HierarchySection.Description = "The managed view tree leaves out secure views. The capture toggles themselves (ViewHierarchyEnabled, CaptureManagedViewTree) are on Setup and in MauiProgram; the Reports tab compares trees.";
        HierarchySection.Add(new ActionButton(HierarchyCapture, log).Does(() => Bugsee.CaptureViewHierarchy()));
    }

    private void Refresh()
    {
        var on = Bugsee.GetAllSecureRects().Length > 0;
        _target.Stroke = on ? Colors.Red : Colors.Gray;
        _target.BackgroundColor = on ? Color.FromArgb("#55FF0000") : Colors.Transparent;
    }

    private void AddNativeSection(ResultLog log, Entry plain)
    {
        var web = new WebView { HeightRequest = 90, Source = new HtmlWebViewSource { Html = "<html><body><h3>Secret web content</h3><input value='1234'></body></html>" } };
#if ANDROID
        NativeSection.Description = "Android overloads of BugseeSecureViews: a view, a WebView and a whole activity.";
        NativeSection.Add(web);
        NativeSection.Add(new ActionButton(new ActionDescriptor("privacy.secure.native-view", "Secure the plain entry (native view)",
            "BugseeSecureViews.AddSecureView(nativeEntryView)", "-> True. The plain entry is now black in the video."), log)
            .Returns(() => BugseeSecureViews.AddSecureView((Android.Views.View)plain.Handler!.PlatformView!)));
        NativeSection.Add(new ActionButton(new ActionDescriptor("privacy.secure.native-view.remove", "Unsecure the plain entry",
            "BugseeSecureViews.RemoveSecureView(nativeEntryView)", "-> True. The plain entry is visible in the video again."), log)
            .Returns(() => BugseeSecureViews.RemoveSecureView((Android.Views.View)plain.Handler!.PlatformView!)));
        NativeSection.Add(new ActionButton(new ActionDescriptor("privacy.secure.webview", "Secure the WebView",
            "BugseeSecureViews.AddSecureWebView(nativeWebView)", "-> True. The WebView content is masked in the video."), log)
            .Returns(() => BugseeSecureViews.AddSecureWebView((Android.Webkit.WebView)web.Handler!.PlatformView!)));
        NativeSection.Add(new ActionButton(new ActionDescriptor("privacy.secure.activity", "Secure the whole activity",
            "BugseeSecureViews.AddSecureActivity(typeof(MainActivity))", "-> True. The whole activity is masked in the video, in every tab."), log)
            .Returns(() => BugseeSecureViews.AddSecureActivity(typeof(MainActivity))));
#elif IOS
        NativeSection.Description = "iOS overloads of BugseeSecureViews: a UIView and a WKWebView.";
        NativeSection.Add(web);
        NativeSection.Add(new ActionButton(new ActionDescriptor("privacy.secure.native-view", "Secure the plain entry (native view)",
            "BugseeSecureViews.AddSecureView(nativeEntryView)", "-> True. The plain entry is now black in the video."), log)
            .Returns(() => BugseeSecureViews.AddSecureView((UIKit.UIView)plain.Handler!.PlatformView!)));
        NativeSection.Add(new ActionButton(new ActionDescriptor("privacy.secure.native-view.remove", "Unsecure the plain entry",
            "BugseeSecureViews.RemoveSecureView(nativeEntryView)", "-> True. The plain entry is visible in the video again."), log)
            .Returns(() => BugseeSecureViews.RemoveSecureView((UIKit.UIView)plain.Handler!.PlatformView!)));
        NativeSection.Add(new ActionButton(new ActionDescriptor("privacy.secure.webview", "Secure the WKWebView",
            "BugseeSecureViews.AddSecureWebView(nativeWebView)", "-> True. The web content is masked in the video."), log)
            .Returns(() => BugseeSecureViews.AddSecureWebView((WebKit.WKWebView)web.Handler!.PlatformView!)));
#endif
    }
}
