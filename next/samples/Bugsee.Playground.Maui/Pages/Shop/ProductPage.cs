using Bugsee.Playground.Core;
using BugseePlayground.Ui;

namespace BugseePlayground;

/// <summary>Step 3: a product; Add to cart sets the attribute cart_items.</summary>
public sealed class ProductPage : ShopPage
{
    private readonly Label _cart = Theme.Text(size: 14);

    public ProductPage(ShopProduct product) : base(ShopStep.Product, product.Name)
    {
        Body.Add(new Image { Source = product.Image, HeightRequest = 140 });
        Body.Add(Theme.Text($"${product.Price:0.00}", size: 18));
        var add = new Button { Text = "Add to cart", AutomationId = "shop.add" };
        add.Clicked += (_, _) =>
        {
            Shop.Flow.AddToCart(product);
            ShowCart();
        };
        var checkout = new Button { Text = "Checkout", AutomationId = "shop.checkout" };
        checkout.Clicked += async (_, _) => await Navigation.PushAsync(new CheckoutPage());
        Body.Add(add);
        Body.Add(_cart);
        Body.Add(checkout);
        ShowCart();
    }

    private void ShowCart() => _cart.Text = $"Cart: {Shop.Flow.Cart.Count} item(s)";
}
