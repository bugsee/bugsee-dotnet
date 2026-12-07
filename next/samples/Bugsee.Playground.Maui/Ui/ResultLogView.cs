using Bugsee.Playground.Core;

namespace BugseePlayground.Ui;

/// <summary>
/// Shows a <see cref="ResultLog"/> (newest line first, monospace) with a Clear button. Every page owns one: <c>new ActionButton(descriptor, Result.Log)</c>.
/// The view creates its own log; assign <see cref="Log"/> to share one.
/// </summary>
public class ResultLogView : ContentView
{
    private readonly Label _lines = Theme.Text(size: 12, mono: true);
    private readonly Label _empty = Theme.Text("Nothing yet. Press an action.", size: 12, muted: true);
    private readonly Button _clear = new() { Text = "Clear", FontSize = 12, Padding = new Thickness(10, 0), HeightRequest = 32 };
    private ResultLog _log = new();

    public ResultLogView()
    {
        var header = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) } };
        header.Add(Theme.Text("Result log", size: 15, attrs: FontAttributes.Bold));
        header.Add(_clear, 1);
        _clear.Clicked += (_, _) => _log.Clear();
        Content = Theme.Card(new VerticalStackLayout { Spacing = 6, Children = { header, _empty, _lines } });
        Attach(_log);
        Refresh();
    }

    public ResultLog Log
    {
        get => _log;
        set
        {
            Detach(_log);
            _log = value;
            Attach(_log);
            Refresh();
        }
    }

    private void Attach(ResultLog log) => log.Changed += OnChanged;

    private void Detach(ResultLog log) => log.Changed -= OnChanged;

    private void OnChanged(object? sender, EventArgs e)
    {
        if (MainThread.IsMainThread)
        {
            Refresh();
        }
        else
        {
            MainThread.BeginInvokeOnMainThread(Refresh);
        }
    }

    private void Refresh()
    {
        var lines = _log.Lines;
        _lines.Text = string.Join("\n", lines);
        _lines.IsVisible = lines.Count > 0;
        _empty.IsVisible = lines.Count == 0;
    }
}
