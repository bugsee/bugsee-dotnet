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
    private static readonly ActionDescriptor BlackoutStart = PrivacyActions.Get("privacy.blackout.start");

    private static readonly ActionDescriptor BlackoutEnd = PrivacyActions.Get("privacy.blackout.end");

    private static readonly ActionDescriptor BlackoutIs = PrivacyActions.Get("privacy.blackout.is");

    private static readonly ActionDescriptor SecureAttached = PrivacyActions.Get("privacy.secure.attached");

    private static readonly ActionDescriptor HierarchyCapture = PrivacyActions.Get("privacy.hierarchy.capture");

    private static readonly ActionDescriptor RectAdd = PrivacyActions.Get("privacy.rect.add");

    private static readonly ActionDescriptor RectRemove = PrivacyActions.Get("privacy.rect.remove");

    private static readonly ActionDescriptor RectList = PrivacyActions.Get("privacy.rect.list");

    private static readonly ActionDescriptor RectClear = PrivacyActions.Get("privacy.rect.remove-all");

    private readonly Border _target = new()
    {
        HeightRequest = 70,
        StrokeThickness = 2,
        Stroke = Colors.Gray,
        Content = new Label { Text = "rectangle target", HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center },
    };

    private readonly AddedRectTracker<BugseeSecureRect> _added = new();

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
            _added.Added(rect);
            Refresh();
            log.Add($"rect {rect.X},{rect.Y} {rect.Width}x{rect.Height}");
        }));
        RectSection.Add(new ActionButton(RectRemove, log).Does(() =>
        {
            if (_added.TakeLast() is { } last)
            {
                Bugsee.RemoveSecureRect(last);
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
            _added.Clear();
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
        NativeSection.Add(new ActionButton(PrivacyActions.Get("privacy.secure.native-view"), log)
            .Returns(() => BugseeSecureViews.AddSecureView((Android.Views.View)plain.Handler!.PlatformView!)));
        NativeSection.Add(new ActionButton(PrivacyActions.Get("privacy.secure.native-view.remove"), log)
            .Returns(() => BugseeSecureViews.RemoveSecureView((Android.Views.View)plain.Handler!.PlatformView!)));
        NativeSection.Add(new ActionButton(PrivacyActions.Get("privacy.secure.webview"), log)
            .Returns(() => BugseeSecureViews.AddSecureWebView((Android.Webkit.WebView)web.Handler!.PlatformView!)));
        NativeSection.Add(new ActionButton(PrivacyActions.Get("privacy.secure.activity"), log)
            .Returns(() => BugseeSecureViews.AddSecureActivity(typeof(MainActivity))));
#elif IOS
        NativeSection.Description = "iOS overloads of BugseeSecureViews: a UIView and a WKWebView.";
        NativeSection.Add(web);
        NativeSection.Add(new ActionButton(PrivacyActions.Get("privacy.secure.native-view"), log)
            .Returns(() => BugseeSecureViews.AddSecureView((UIKit.UIView)plain.Handler!.PlatformView!)));
        NativeSection.Add(new ActionButton(PrivacyActions.Get("privacy.secure.native-view.remove"), log)
            .Returns(() => BugseeSecureViews.RemoveSecureView((UIKit.UIView)plain.Handler!.PlatformView!)));
        NativeSection.Add(new ActionButton(PrivacyActions.Get("privacy.secure.webview"), log)
            .Returns(() => BugseeSecureViews.AddSecureWebView((WebKit.WKWebView)web.Handler!.PlatformView!)));
#endif
    }
}
