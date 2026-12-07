using Bugsee.Playground.Core;
using BugseePlayground.Ui;
using BugseePlugin.Maui;

namespace BugseePlayground;

/// <summary>Step 1: e-mail and a secure password; the credentials are POSTed to the demo echo and the shop's network filter redacts the password.</summary>
public sealed class SignInPage : ShopPage
{
    private readonly Entry _email = new() { Placeholder = "e-mail", Keyboard = Keyboard.Email, Text = "jane@example.com", AutomationId = "shop.email" };
    private readonly Entry _password = new() { Placeholder = "password", IsPassword = true, Text = "hunter2", AutomationId = "shop.password" };
    private readonly Switch _remember = new() { AutomationId = "shop.remember" };
    private readonly Label _status = Theme.Text(size: 13);

    public SignInPage() : base(ShopStep.SignIn, "Sign in")
    {
        BugseeSecure.SetIsSecure(_password, true);
        var sign = new Button { Text = "Sign in", AutomationId = "shop.signin" };
        sign.Clicked += async (_, _) => await SignInAsync(sign);
        Body.Add(_email);
        Body.Add(_password);
        Body.Add(new HorizontalStackLayout { Spacing = 8, Children = { _remember, Theme.Text("Remember me (sets the user identifier)", size: 14) } });
        Body.Add(sign);
        Body.Add(_status);
    }

    private async Task SignInAsync(Button sign)
    {
        sign.IsEnabled = false;
        try
        {
            using var http = Shop.CreateHttp();
            await ShopApi.SignInAsync(http, Shop.Api, _email.Text ?? string.Empty, _password.Text ?? string.Empty);
            Shop.Flow.SignedIn(_email.Text ?? string.Empty, _remember.IsToggled);
            await Navigation.PushAsync(new ProductsPage());
        }
        catch (Exception e)
        {
            _status.Text = "Sign in failed: " + e.Message;
        }
        finally
        {
            sign.IsEnabled = true;
        }
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        // Popped (the user went back to Home) rather than covered by the next page: the run is over.
        Dispatcher.Dispatch(() =>
        {
            if (!Navigation.NavigationStack.Contains(this))
            {
                Shop.Flow.Abandon();
            }
        });
    }
}
