using Bugsee.Playground.Core;
using BugseePlayground.Ui;
using BugseePlugin.Maui;

namespace BugseePlayground;

/// <summary>Step 4: card fields are secure views, the address is not. The segmented control picks how Pay ends: success, declined (402) or a deliberate crash.</summary>
public sealed class CheckoutPage : ShopPage
{
    private static readonly string[] Outcomes = { "Success", "Declined", "Bug" };

    private readonly Label _status = Theme.Text(size: 14);
    private ShopPayment _outcome = ShopPayment.Success;

    public CheckoutPage() : base(ShopStep.Checkout, "Checkout")
    {
        Body.Add(Theme.Text($"{Shop.Flow.Cart.Count} item(s), total ${Shop.Flow.Cart.Total:0.00}", size: 16));

        var card = new Entry { Placeholder = "card number", Keyboard = Keyboard.Numeric, Text = "4111 1111 1111 1111", AutomationId = "shop.card" };
        var expiry = new Entry { Placeholder = "MM/YY", Text = "12/30", AutomationId = "shop.expiry" };
        var cvv = new Entry { Placeholder = "CVV", Keyboard = Keyboard.Numeric, IsPassword = true, Text = "123", AutomationId = "shop.cvv" };
        foreach (var secure in new[] { card, expiry, cvv })
        {
            BugseeSecure.SetIsSecure(secure, true);
            Body.Add(secure);
        }
        Body.Add(Muted("Card number, expiry and CVV are secure. The address below is not (for comparison)."));
        Body.Add(new Entry { Placeholder = "shipping address", Text = "1 Example Street, Springfield", AutomationId = "shop.address" });

        Body.Add(Theme.Text("Pay outcome", size: 14, attrs: FontAttributes.Bold));
        Body.Add(Segments());
        var pay = new Button { Text = "Pay", AutomationId = "shop.pay" };
        pay.Clicked += async (_, _) => await PayAsync(pay);
        Body.Add(pay);
        Body.Add(_status);
    }

    private View Segments()
    {
        var row = new HorizontalStackLayout { Spacing = 8 };
        var buttons = new List<Button>();
        for (var i = 0; i < Outcomes.Length; i++)
        {
            var outcome = (ShopPayment)i;
            var b = new Button { Text = Outcomes[i], AutomationId = "shop.outcome." + Outcomes[i].ToLowerInvariant() };
            b.Clicked += (_, _) =>
            {
                _outcome = outcome;
                Mark(buttons);
            };
            buttons.Add(b);
            row.Add(b);
        }
        Mark(buttons);
        return row;
    }

    private void Mark(List<Button> buttons)
    {
        for (var i = 0; i < buttons.Count; i++)
        {
            var selected = (int)_outcome == i;
            buttons[i].Opacity = selected ? 1 : 0.5;
            buttons[i].FontAttributes = selected ? FontAttributes.Bold : FontAttributes.None;
        }
    }

    private async Task PayAsync(Button pay)
    {
        if (_outcome == ShopPayment.Bug)
        {
            var go = await DisplayAlert("Deliberate bug", "The app will crash on purpose (a null dereference).\nReopen the app to send the report.", "Crash", "Cancel");
            if (!go)
            {
                return;
            }
            await Shop.Flow.CompletePaymentAsync(ShopPayment.Bug);
            await Task.Delay(300); // let the tap be captured
            Dispatcher.Dispatch(CrashOnPurpose);
            return;
        }

        pay.IsEnabled = false;
        try
        {
            using var http = Shop.CreateHttp();
            var status = await ShopApi.PayAsync(http, Shop.Api, _outcome);
            var result = await Shop.Flow.CompletePaymentAsync(status == System.Net.HttpStatusCode.OK ? ShopPayment.Success : ShopPayment.Declined);
            if (result == ShopPayResult.Paid)
            {
                _status.Text = "Paid.";
                await ToastAsync("Order placed");
                await Navigation.PopToRootAsync();
            }
            else
            {
                _status.Text = "Payment declined (HTTP 402). Reported as a handled exception.";
            }
        }
        catch (Exception e)
        {
            _status.Text = "Payment failed: " + e.Message;
        }
        finally
        {
            pay.IsEnabled = true;
        }
    }

    private sealed class Order
    {
        public decimal Total { get; init; }
    }

    private static Order? FindOrder() => null; // nothing ever creates one

    /// <summary>The deliberate bug: the order was never created, so reading its total is a NullReferenceException that nothing catches.</summary>
    private static void CrashOnPurpose() => Console.WriteLine(FindOrder()!.Total);
}
