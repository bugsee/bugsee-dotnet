namespace BugseePlayground.Ui;

/// <summary>
/// A titled group of controls. In XAML its children are the content: <c>&lt;ui:Section Title="Logs"&gt; ... &lt;/ui:Section&gt;</c>. In code call <see cref="Add"/>.
/// </summary>
[ContentProperty(nameof(Body))]
public class Section : ContentView
{
    public static readonly BindableProperty TitleProperty = BindableProperty.Create(nameof(Title), typeof(string), typeof(Section), string.Empty,
        propertyChanged: (b, _, v) => ((Section)b).Refresh());

    public static readonly BindableProperty DescriptionProperty = BindableProperty.Create(nameof(Description), typeof(string), typeof(Section), string.Empty,
        propertyChanged: (b, _, v) => ((Section)b).Refresh());

    private readonly Label _title = Theme.Text(size: 17, attrs: FontAttributes.Bold);
    private readonly Label _description = Theme.Text(size: 13, muted: true);
    private readonly VerticalStackLayout _body = new() { Spacing = 8 };

    public Section()
    {
        _title.Margin = new Thickness(0, 4, 0, 0);
        Content = new VerticalStackLayout { Spacing = 6, Children = { _title, _description, _body } };
        Refresh();
    }

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    /// <summary>Optional one or two sentences under the title.</summary>
    public string Description
    {
        get => (string)GetValue(DescriptionProperty);
        set => SetValue(DescriptionProperty, value);
    }

    /// <summary>The children (the XAML content property).</summary>
    public IList<IView> Body => _body.Children;

    public Section Add(View view)
    {
        _body.Children.Add(view);
        return this;
    }

    private void Refresh()
    {
        _title.Text = Title;
        _title.IsVisible = !string.IsNullOrEmpty(Title);
        _description.Text = Description;
        _description.IsVisible = !string.IsNullOrEmpty(Description);
    }
}
