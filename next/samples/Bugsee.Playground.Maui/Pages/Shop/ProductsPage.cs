using Bugsee.Playground.Core;
using BugseePlayground.Ui;

namespace BugseePlayground;

/// <summary>Step 2: products from the demo API with images, pull to refresh, and a flaky toggle (every third load returns 500).</summary>
public sealed class ProductsPage : ShopPage
{
    private readonly RefreshView _refresh = new() { AutomationId = "shop.refresh" };
    private readonly VerticalStackLayout _list = new() { Spacing = 8 };
    private readonly Label _error = Theme.Text(size: 14);
    private readonly ToggleRow _flaky = new() { Text = "Flaky", Detail = "While on, every third load returns HTTP 500.", IsToggled = Shop.Flow.Flaky.Enabled };

    public ProductsPage() : base(ShopStep.Products, "Products")
    {
        _error.SetAppThemeColor(Label.TextColorProperty, Theme.DangerLight, Theme.DangerDark);
        _flaky.Toggled += (_, _) => Shop.Flow.Flaky.Enabled = _flaky.IsToggled;
        Body.Add(_flaky);
        Body.Add(_error);
        Body.Add(_list);
        WrapScroller(_refresh);
        _refresh.Command = new Command(async () =>
        {
            Shop.Flow.ProductsRefreshed();
            await LoadAsync();
            _refresh.IsRefreshing = false;
        });
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_list.Count == 0)
        {
            await LoadAsync();
        }
    }

    private async Task LoadAsync()
    {
        try
        {
            using var http = Shop.CreateHttp();
            var products = await ShopApi.LoadProductsAsync(http, Shop.Api, Shop.Flow.Flaky.NextLoadFails());
            _error.Text = string.Empty;
            _list.Clear();
            foreach (var p in products)
            {
                _list.Add(Row(p));
            }
        }
        catch (ShopHttpException e)
        {
            _error.Text = e.Message + " (pull to refresh to retry)";
            await Shop.Flow.ProductsFailedAsync(e);
        }
    }

    private View Row(ShopProduct p)
    {
        var grid = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star) }, ColumnSpacing = 12 };
        grid.Add(new Image { Source = p.Image, WidthRequest = 56, HeightRequest = 56 });
        grid.Add(new VerticalStackLayout { Children = { Theme.Text(p.Name, size: 16, attrs: FontAttributes.Bold), Muted($"${p.Price:0.00}") }, VerticalOptions = LayoutOptions.Center }, 1);
        var card = Theme.Card(grid);
        card.AutomationId = "shop.product." + p.Id;
        var tap = new TapGestureRecognizer();
        tap.Tapped += async (_, _) =>
        {
            Shop.Flow.ProductViewed(p);
            await Navigation.PushAsync(new ProductPage(p));
        };
        card.GestureRecognizers.Add(tap);
        return card;
    }
}
