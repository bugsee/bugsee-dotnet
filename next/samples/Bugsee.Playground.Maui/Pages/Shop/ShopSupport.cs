using BugseePlayground.Session;
using Bugsee.Playground.Core;
using BugseePlayground.Ui;
using BugseePlugin;

namespace BugseePlayground;

using Bugsee = BugseePlugin.Bugsee;

/// <summary>The shop's Bugsee calls over the public facade. Only <see cref="ShopFlow"/> uses it; pages never call Bugsee for the flow themselves.</summary>
internal sealed class AppShopBugsee : IShopBugsee
{
    public IBugseeTransaction StartTransaction(string name, string operation) => Bugsee.StartTransaction(name, operation);
    public void SetUserIdentifier(string? id) => Bugsee.SetUserIdentifier(id);
    public bool SetAttribute(string name, object value) => Bugsee.SetAttribute(name, value);
    public void AddBreadcrumb(string message, string category) => Bugsee.AddBreadcrumb(new BugseeBreadcrumb(message, category));
    public bool Event(string name, IDictionary<string, object>? parameters) => Bugsee.Event(name, parameters);
    public Task<bool> LogException(Exception error, string? domain, ExceptionReportTag? tag)
    {
        if (tag == null)
        {
            return Bugsee.LogException(error, domain);
        }
        ReportHandlers.Install();
        return ReportHandlers.Tagger.LogAsync(tag, () => Bugsee.LogException(error, domain));
    }
    public void SetNetworkEventFilter(Func<BugseeNetworkEventInfo, BugseeNetworkEventInfo?>? filter) => PlaygroundNetworkFilter.Set(filter);
    public Action SaveNetworkEventFilter() => PlaygroundNetworkFilter.Save();
}

/// <summary>Entry to the shop from Home, and the state the four shop pages share.</summary>
public static class Shop
{
    private static bool _registered;

    public static ShopFlow Flow { get; } = new(new AppShopBugsee());

    /// <summary>The shop always runs against the bundled offline mock, so it works without a network.</summary>
    public static DemoApi Api { get; } = new(DemoApiMode.Offline);

    /// <summary>A client whose traffic Bugsee captures (the shop's network filter redacts passwords).</summary>
    public static HttpClient CreateHttp() => new(Bugsee.GetHttpMessageHandler(new ShopMockHandler(new DemoMockHandler())));

    /// <summary>Starts a fresh checkout run and opens the sign-in page.</summary>
    public static async Task OpenAsync()
    {
        if (!_registered)
        {
            Routing.RegisterRoute("shop", typeof(SignInPage));
            _registered = true;
        }
        Flow.Begin();
        await Shell.Current.GoToAsync("shop");
    }
}

/// <summary>A collapsible "What Bugsee captured here" note.</summary>
public sealed class CaptureNote : ContentView
{
    public CaptureNote(ShopStep step)
    {
        var text = Theme.Text(ShopNotes.For(step), size: 13, muted: true);
        text.IsVisible = false;
        var header = new Button { Text = "What Bugsee captured here  (show)", AutomationId = "shop.note." + step.ToString().ToLowerInvariant(), BackgroundColor = Colors.Transparent };
        header.SetAppThemeColor(Button.TextColorProperty, Theme.AccentLight, Theme.AccentDark);
        header.Clicked += (_, _) =>
        {
            text.IsVisible = !text.IsVisible;
            header.Text = "What Bugsee captured here  (" + (text.IsVisible ? "hide" : "show") + ")";
        };
        Content = Theme.Card(new VerticalStackLayout { Spacing = 4, Children = { header, text } });
    }
}

/// <summary>Common frame of the shop pages: scrolling body, the capture note, the "Report a problem" header button and a toast.</summary>
public abstract class ShopPage : ContentPage
{
    private readonly ShopStep _step;
    private readonly Border _toast;
    private readonly Grid _frame;
    private readonly Label _toastText = Theme.Text(size: 14, attrs: FontAttributes.Bold);

    protected ShopPage(ShopStep step, string title)
    {
        _step = step;
        Title = title;
        var report = new ToolbarItem { Text = "Report a problem", AutomationId = "shop.report" };
        report.Clicked += (_, _) => Bugsee.ShowReport("Problem on " + title);
        ToolbarItems.Add(report);

        Body = new VerticalStackLayout { Padding = 16, Spacing = 12 };
        Body.Add(Theme.Text(title, size: 22, attrs: FontAttributes.Bold));
        Body.Add(new CaptureNote(step));
        Scroller = new ScrollView { Content = Body };

        _toast = Theme.Card(_toastText, outlined: true);
        _toast.IsVisible = false;
        _toast.VerticalOptions = LayoutOptions.End;
        _toast.Margin = new Thickness(24, 0, 24, 24);
        _toast.AutomationId = "shop.toast";
        _frame = new Grid { Children = { Scroller, _toast } };
        Content = _frame;
    }

    protected VerticalStackLayout Body { get; }

    protected ScrollView Scroller { get; }

    /// <summary>Puts <paramref name="wrapper"/> in place of the bare scroller; the wrapper must hold <see cref="Scroller"/> (the products list adds pull to refresh).</summary>
    protected void WrapScroller(ContentView wrapper)
    {
        _frame.Children.Remove(Scroller);
        wrapper.Content = Scroller;
        _frame.Children.Insert(0, wrapper);
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        Shop.Flow.EnterStep(_step);
    }

    protected async Task ToastAsync(string text)
    {
        _toastText.Text = text;
        _toast.IsVisible = true;
        await Task.Delay(2500);
        _toast.IsVisible = false;
    }

    protected static Label Muted(string text) => Theme.Text(text, size: 13, muted: true);
}

/// <summary>
/// The network filter is process-wide and cannot be read back, so every Playground change goes through here: the Capture tab sets and clears
/// it, and the shop saves whatever is in force before it installs its own and puts that back when it finishes.
/// </summary>
public static class PlaygroundNetworkFilter
{
    private static Action _reapply = () => Bugsee.ClearNetworkEventFilter();

    public static void Set(Func<BugseeNetworkEventInfo, BugseeNetworkEventInfo?>? filter)
    {
        Bugsee.SetNetworkEventFilter(filter);
        _reapply = () => Bugsee.SetNetworkEventFilter(filter);
    }

    public static void Set(Action<IBugseeNetworkEvent, Action<IBugseeNetworkEvent?>> handler)
    {
        Bugsee.SetNetworkEventFilter(handler);
        _reapply = () => Bugsee.SetNetworkEventFilter(handler);
    }

    public static void Clear()
    {
        Bugsee.ClearNetworkEventFilter();
        _reapply = () => Bugsee.ClearNetworkEventFilter();
    }

    /// <summary>The action that re-installs the filter in force now.</summary>
    public static Action Save() => _reapply;
}
