namespace BugseePlayground.Ui;

/// <summary>A label (and optional detail line) with a switch. <see cref="IsToggled"/> binds two-way; <see cref="Toggled"/> fires on user and code changes.</summary>
public class ToggleRow : ContentView
{
    public static readonly BindableProperty TextProperty = BindableProperty.Create(nameof(Text), typeof(string), typeof(ToggleRow), string.Empty,
        propertyChanged: (b, _, v) => ((ToggleRow)b).Refresh());

    public static readonly BindableProperty DetailProperty = BindableProperty.Create(nameof(Detail), typeof(string), typeof(ToggleRow), string.Empty,
        propertyChanged: (b, _, v) => ((ToggleRow)b).Refresh());

    public static readonly BindableProperty IsToggledProperty = BindableProperty.Create(nameof(IsToggled), typeof(bool), typeof(ToggleRow), false,
        BindingMode.TwoWay, propertyChanged: (b, _, v) => ((ToggleRow)b).OnIsToggled((bool)v));

    private readonly Label _text = Theme.Text(size: 15);
    private readonly Label _detail = Theme.Text(size: 12, muted: true);
    private readonly Switch _switch = new() { VerticalOptions = LayoutOptions.Center };

    public ToggleRow()
    {
        var texts = new VerticalStackLayout { Spacing = 2, VerticalOptions = LayoutOptions.Center, Children = { _text, _detail } };
        var grid = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) }, ColumnSpacing = 8 };
        grid.Add(texts);
        grid.Add(_switch, 1);
        _switch.Toggled += (_, e) => IsToggled = e.Value;
        Content = grid;
        Refresh();
    }

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public string Detail
    {
        get => (string)GetValue(DetailProperty);
        set => SetValue(DetailProperty, value);
    }

    public bool IsToggled
    {
        get => (bool)GetValue(IsToggledProperty);
        set => SetValue(IsToggledProperty, value);
    }

    public event EventHandler<ToggledEventArgs>? Toggled;

    private void OnIsToggled(bool value)
    {
        if (_switch.IsToggled != value)
        {
            _switch.IsToggled = value;
        }
        Toggled?.Invoke(this, new ToggledEventArgs(value));
    }

    private void Refresh()
    {
        _text.Text = Text;
        _detail.Text = Detail;
        _detail.IsVisible = !string.IsNullOrEmpty(Detail);
        SemanticProperties.SetDescription(_switch, Text);
    }
}
