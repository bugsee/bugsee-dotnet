using BugseePlugin;

namespace Bugsee.Playground.Core;

public enum ShopStep
{
    SignIn,
    Products,
    Product,
    Checkout,
}

public enum ShopPayResult
{
    Paid,
    Declined,
    /// <summary>The caller must now crash on purpose.</summary>
    Crash,
}

/// <summary>The 402 of the payment call, reported as a handled exception.</summary>
public sealed class ShopPaymentDeclinedException : Exception
{
    public ShopPaymentDeclinedException() : base("Payment declined: HTTP 402") { }
}

/// <summary>The few Bugsee calls the shop makes. The app implements it over the static facade; tests use a fake.</summary>
public interface IShopBugsee
{
    IBugseeTransaction StartTransaction(string name, string operation);
    void SetUserIdentifier(string? id);
    bool SetAttribute(string name, object value);
    void AddBreadcrumb(string message, string category);
    bool Event(string name, IDictionary<string, object>? parameters);
    Task<bool> LogException(Exception error, string? domain, ExceptionReportTag? tag);
    void SetNetworkEventFilter(Func<BugseeNetworkEventInfo, BugseeNetworkEventInfo?>? filter);

    /// <summary>Captures the network filter in force now (set by the Capture tab or never) and returns the action that puts it back.</summary>
    Action SaveNetworkEventFilter();
}

/// <summary>
/// The shop's whole flow: one "checkout" transaction with a span per step, plus the breadcrumb, event, attribute and exception each screen records.
/// Pages call it and show the result; no page calls Bugsee on its own.
/// </summary>
public sealed class ShopFlow
{
    public const string TransactionName = "checkout";
    public const string TransactionOperation = "shop.flow";
    public const string BreadcrumbCategory = "shop";
    public const string ProductsDomain = "shop.products";
    public const string PaymentDomain = "shop.payment";

    /// <summary>Set on the declined-payment report by the report handler (LogException itself has no labels or severity).</summary>
    public static readonly ExceptionReportTag DeclinedTag = new(PaymentDomain, new[] { "shop", "payment-declined" }, BugseeSeverityLevel.High);

    private readonly IShopBugsee _bugsee;
    private IBugseeTransaction? _transaction;
    private IBugseeSpan? _step;
    private ShopStep? _stepKind;
    private Action? _restoreFilter;

    public ShopFlow(IShopBugsee bugsee) => _bugsee = bugsee;

    public ShopCart Cart { get; } = new();

    public FlakyGate Flaky { get; } = new();

    /// <summary>Starts a fresh run: abandons a previous one, empties the cart and opens the transaction.</summary>
    public void Begin()
    {
        Abandon();
        Cart.Clear();
        _transaction = _bugsee.StartTransaction(TransactionName, TransactionOperation);
        _restoreFilter = _bugsee.SaveNetworkEventFilter();
        _bugsee.SetNetworkEventFilter(ShopFilters.RedactPassword);
    }

    public static string OperationFor(ShopStep step) => "shop." + step.ToString().ToLowerInvariant();

    /// <summary>Opens the span of <paramref name="step"/>, finishing the previous step's span Ok. Entering the current step again does nothing.</summary>
    public void EnterStep(ShopStep step)
    {
        if (_transaction == null || _stepKind == step)
        {
            return;
        }
        _step?.Finish(BugseeSpanStatus.Ok);
        _step = _transaction.StartChild(OperationFor(step), step.ToString());
        _stepKind = step;
    }

    public void SignedIn(string email, bool remember)
    {
        if (remember)
        {
            _bugsee.SetUserIdentifier(email);
        }
    }

    public void ProductsRefreshed() => _bugsee.AddBreadcrumb("Products refreshed", BreadcrumbCategory);

    public void ProductViewed(ShopProduct product) => _bugsee.Event("product_viewed", new Dictionary<string, object> { { "id", product.Id } });

    public int AddToCart(ShopProduct product)
    {
        var count = Cart.Add(product);
        _bugsee.SetAttribute("cart_items", count);
        return count;
    }

    public Task ProductsFailedAsync(Exception error) => _bugsee.LogException(error, ProductsDomain, null);

    /// <summary>Records how Pay ended. <see cref="ShopPayment.Bug"/> returns <see cref="ShopPayResult.Crash"/> and leaves everything open for the crash.</summary>
    public async Task<ShopPayResult> CompletePaymentAsync(ShopPayment outcome)
    {
        switch (outcome)
        {
            case ShopPayment.Success:
                Finish(BugseeSpanStatus.Ok);
                Cart.Clear();
                return ShopPayResult.Paid;
            case ShopPayment.Declined:
                await _bugsee.LogException(new ShopPaymentDeclinedException(), PaymentDomain, DeclinedTag).ConfigureAwait(false);
                Finish(BugseeSpanStatus.Error);
                return ShopPayResult.Declined;
            default:
                _bugsee.AddBreadcrumb("Pay pressed with the bug outcome", BreadcrumbCategory);
                return ShopPayResult.Crash;
        }
    }

    /// <summary>Leaves the shop without paying: open spans end Cancelled. Safe to call any number of times.</summary>
    public void Abandon() => Finish(BugseeSpanStatus.Cancelled);

    private void Finish(BugseeSpanStatus status)
    {
        if (_transaction == null)
        {
            return;
        }
        _step?.Finish(status);
        _transaction.Finish(status);
        _transaction = null;
        _step = null;
        _stepKind = null;
        _restoreFilter?.Invoke();
        _restoreFilter = null;
    }
}

/// <summary>The "What Bugsee captured here" text of each shop screen (the Expect lines of the shop).</summary>
public static class ShopNotes
{
    public static string For(ShopStep step) => step switch
    {
        ShopStep.SignIn => "The video shows the password masked (BugseeSecure) while the e-mail stays visible. The POST to the echo endpoint appears in network capture with " +
            "the password shown as \"***\" (the shop's network filter). With Remember me, the report's user is the e-mail (SetUserIdentifier). The span shop.signin is part of the checkout transaction.",
        ShopStep.Products => "Pull to refresh adds the breadcrumb \"Products refreshed\"; tapping a product records the event product_viewed with its id. " +
            "With Flaky on, every third load returns HTTP 500: it shows here, appears in network capture and is reported as a handled exception (domain shop.products). Span: shop.products.",
        ShopStep.Product => "Add to cart sets the attribute cart_items to the number of items (see it in the report's attributes). Span: shop.product.",
        ShopStep.Checkout => "Card number, expiry and CVV are secure views: blacked out in the video. The shipping address is not, for comparison. " +
            "Success ends the transaction Ok. Declined (HTTP 402) is reported as a handled exception (domain shop.payment; the report carries the labels shop and payment-declined and severity High, set by a report handler) and the transaction ends Error. " +
            "Bug crashes the app on purpose: reopen the app to send the report, which carries the whole flow. Span: shop.checkout.",
        _ => throw new ArgumentOutOfRangeException(nameof(step)),
    };
}
