namespace BugseePlayground.Ui;

public enum BannerKind
{
    Info,
    Warning,
    Error,
}

/// <summary>
/// A coloured message strip, hidden while <see cref="Text"/> is empty, so a page can bind it to a status string: <c>Banner.Text = null</c> hides it.
/// An optional button (<see cref="ActionText"/> and <see cref="ActionClicked"/>) offers a fix.
/// </summary>
public class Banner : ContentView
{
    public static readonly BindableProperty TextProperty = BindableProperty.Create(nameof(Text), typeof(string), typeof(Banner), null,
        propertyChanged: (b, _, _) => ((Banner)b).Refresh());

    public static readonly BindableProperty KindProperty = BindableProperty.Create(nameof(Kind), typeof(BannerKind), typeof(Banner), BannerKind.Info,
        propertyChanged: (b, _, _) => ((Banner)b).Refresh());

    public static readonly BindableProperty ActionTextProperty = BindableProperty.Create(nameof(ActionText), typeof(string), typeof(Banner), null,
        propertyChanged: (b, _, _) => ((Banner)b).Refresh());

    private readonly Label _label = new() { FontSize = 14 };
    private readonly Button _action = new() { FontSize = 13, HorizontalOptions = LayoutOptions.Start, Padding = new Thickness(10, 0), HeightRequest = 34 };
    private readonly Border _border;

    public Banner()
    {
        _action.Clicked += (_, _) => ActionClicked?.Invoke(this, EventArgs.Empty);
        _border = new Border
        {
            Padding = new Thickness(12, 10),
            StrokeThickness = 1,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 8 },
            Content = new VerticalStackLayout { Spacing = 6, Children = { _label, _action } },
        };
        Content = _border;
        Refresh();
    }

    public string? Text
    {
        get => (string?)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public BannerKind Kind
    {
        get => (BannerKind)GetValue(KindProperty);
        set => SetValue(KindProperty, value);
    }

    public string? ActionText
    {
        get => (string?)GetValue(ActionTextProperty);
        set => SetValue(ActionTextProperty, value);
    }

    public event EventHandler? ActionClicked;

    private void Refresh()
    {
        IsVisible = !string.IsNullOrWhiteSpace(Text);
        _label.Text = Text;
        _action.Text = ActionText;
        _action.IsVisible = !string.IsNullOrEmpty(ActionText);
        var (bg, stroke) = Kind switch
        {
            BannerKind.Error => (Color.FromArgb("#33FF3B30"), Color.FromArgb("#FF3B30")),
            BannerKind.Warning => (Color.FromArgb("#33F2B01E"), Color.FromArgb("#F2B01E")),
            _ => (Color.FromArgb("#330B5FFF"), Color.FromArgb("#0B5FFF")),
        };
        _border.BackgroundColor = bg;
        _border.Stroke = stroke;
        _label.SetAppThemeColor(Label.TextColorProperty, Theme.TextLight, Theme.TextDark);
    }
}
