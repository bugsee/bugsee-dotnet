using Bugsee.Playground.Core;

namespace BugseePlayground.Ui;

/// <summary>
/// One Bugsee call as a button: the label, the exact call in monospace, a gray "Expect:" line and, when the descriptor has one, a known-issue badge.
/// Pressing it (after a confirmation for a destructive action) runs the call and writes its returned value or exception to the page's <see cref="ResultLog"/>.
/// <code>
/// Section.Add(new ActionButton(Actions.SetUser, Result.Log).Does(() => Bugsee.SetUserIdentifier("jane")));
/// Section.Add(new ActionButton(Actions.GetUser, Result.Log).Returns(() => Bugsee.GetUserIdentifier()));
/// </code>
/// </summary>
public class ActionButton : ContentView
{
    /// <summary>Delay between the confirmation tap and a destructive call, so the tap's breadcrumb and video frame are captured first.</summary>
    public static readonly TimeSpan DestructiveDelay = TimeSpan.FromMilliseconds(300);

    private readonly ResultLog _log;
    private readonly Button _button;
    private Func<ResultLog, Task>? _run;

    public ActionButton(ActionDescriptor descriptor, ResultLog log)
    {
        Descriptor = descriptor;
        _log = log;
        _button = new Button { Text = descriptor.Label, HorizontalOptions = LayoutOptions.Fill };
        _button.Clicked += async (_, _) => await ExecuteAsync();
        AutomationId = descriptor.Id;
        _button.AutomationId = descriptor.Id;
        SemanticProperties.SetDescription(_button, descriptor.Label + ". " + descriptor.CallText + ". " + descriptor.ExpectLine);

        var stack = new VerticalStackLayout { Spacing = 4 };
        stack.Add(_button);
        var call = Theme.Text(descriptor.CallText, size: 12, mono: true);
        call.AutomationId = descriptor.Id + ".call";
        stack.Add(call);
        stack.Add(Theme.Text(descriptor.ExpectLine, size: 12, muted: true));
        if (descriptor.KnownIssue is { } issue)
        {
            stack.Add(new KnownIssueBadge(issue));
        }
        if (descriptor.NeedsConfirm)
        {
            stack.Add(Theme.Text("Asks for confirmation first.", size: 11, muted: true));
        }
        Content = stack;
    }

    public ActionDescriptor Descriptor { get; }

    /// <summary>True while the call runs; the button is disabled meanwhile.</summary>
    public bool IsRunning { get; private set; }

    /// <summary>Runs a call that returns nothing; the log gets <c>-&gt; ok</c>.</summary>
    public ActionButton Does(Action call)
    {
        _run = log =>
        {
            log.Run(call);
            return Task.CompletedTask;
        };
        return this;
    }

    /// <summary>Runs a call that returns a value; the log gets <c>-&gt; value</c>.</summary>
    public ActionButton Returns<T>(Func<T> call)
    {
        _run = log =>
        {
            log.Run(call);
            return Task.CompletedTask;
        };
        return this;
    }

    /// <summary>Runs an async call that returns nothing; the log gets <c>-&gt; ok</c> once it completes.</summary>
    public ActionButton DoesAsync(Func<Task> call)
    {
        _run = log => log.RunAsync(call);
        return this;
    }

    /// <summary>Runs an async call that returns a value; the log gets <c>-&gt; value</c> once it completes.</summary>
    public ActionButton ReturnsAsync<T>(Func<Task<T>> call)
    {
        _run = log => log.RunValueAsync(call);
        return this;
    }

    /// <summary>Does what a press does (confirmation included). Public so a page, or a test on a device, can trigger it.</summary>
    public async Task ExecuteAsync()
    {
        if (IsRunning)
        {
            return;
        }
        if (_run == null)
        {
            _log.Add("!! " + Descriptor.Id + ": no call attached (use Does, Returns, DoesAsync or ReturnsAsync)");
            return;
        }
        IsRunning = true;
        _button.IsEnabled = false;
        try
        {
            if (Descriptor.NeedsConfirm)
            {
                var page = Application.Current?.MainPage;
                var ok = page != null && await page.DisplayAlert(Descriptor.Label, Descriptor.CallText + "\n\n" + Descriptor.ExpectLine, "Run", "Cancel");
                if (!ok)
                {
                    return;
                }
                await Task.Delay(DestructiveDelay);
            }
            await _run(_log);
        }
        finally
        {
            IsRunning = false;
            _button.IsEnabled = true;
        }
    }
}
