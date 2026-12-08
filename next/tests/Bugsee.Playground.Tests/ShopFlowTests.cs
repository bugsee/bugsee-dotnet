using Bugsee.Playground.Core;
using BugseePlugin;
using Xunit;

namespace Bugsee.Playground.Tests;

public class ShopFlowTests
{
    private sealed class Span : IBugseeTransaction
    {
        public Span(string operation, string? description = null) { Operation = operation; Description = description; }
        public string Operation { get; }
        public string? Description { get; private set; }
        public string? Name { get; set; }
        public bool IsFinished { get; private set; }
        public BugseeSpanStatus? Status { get; private set; }
        public List<Span> Children { get; } = new();
        public IBugseeSpan SetName(string name) { Name = name; return this; }
        public IBugseeSpan SetDescription(string? d) { Description = d; return this; }
        public IBugseeSpan SetAttribute(string key, object value) => this;
        public IBugseeSpan SetStatus(BugseeSpanStatus status) { Status = status; return this; }
        public IBugseeSpan StartChild(string operation, string? description = null) { var c = new Span(operation, description); Children.Add(c); return c; }
        public void Finish(BugseeSpanStatus? status = null) { IsFinished = true; Status = status ?? Status; }
        public void Dispose() { }
    }

    private sealed class Fake : IShopBugsee
    {
        public Span? Transaction;
        public string? TransactionName;
        public string? User = "unset";
        public readonly Dictionary<string, object> Attributes = new();
        public readonly List<(string Message, string Category)> Crumbs = new();
        public readonly List<(string Name, IDictionary<string, object>? Data)> Events = new();
        public readonly List<(Exception Error, string? Domain, ExceptionReportTag? Tag)> Logged = new();
        public Func<BugseeNetworkEventInfo, BugseeNetworkEventInfo?>? Filter;
        public IBugseeTransaction StartTransaction(string name, string operation) { TransactionName = name; return Transaction = new Span(operation); }
        public void SetUserIdentifier(string? id) => User = id;
        public bool SetAttribute(string name, object value) { Attributes[name] = value; return true; }
        public void AddBreadcrumb(string message, string category) => Crumbs.Add((message, category));
        public bool Event(string name, IDictionary<string, object>? data) { Events.Add((name, data)); return true; }
        public Task<bool> LogException(Exception error, string? domain, ExceptionReportTag? tag) { Logged.Add((error, domain, tag)); return Task.FromResult(true); }
        public void SetNetworkEventFilter(Func<BugseeNetworkEventInfo, BugseeNetworkEventInfo?>? filter) => Filter = filter;
        public Action SaveNetworkEventFilter() { var previous = Filter; return () => Filter = previous; }
    }

    private static readonly ShopProduct Mug = new("p1", "Mug", 9.5m, "mug");

    [Fact]
    public async Task Finishing_the_shop_restores_the_filter_that_was_set_before_it()
    {
        var f = new Fake { Filter = PlaygroundFilters.RedactAuthorization };
        var flow = new ShopFlow(f);
        flow.Begin();
        Assert.Equal((Func<BugseeNetworkEventInfo, BugseeNetworkEventInfo?>)ShopFilters.RedactPassword, f.Filter);
        flow.AddToCart(Mug);
        flow.EnterStep(ShopStep.Checkout);
        await flow.CompletePaymentAsync(ShopPayment.Success);
        Assert.Equal((Func<BugseeNetworkEventInfo, BugseeNetworkEventInfo?>)PlaygroundFilters.RedactAuthorization, f.Filter);
    }

    [Fact]
    public void Abandoning_the_shop_restores_the_previous_filter_and_a_restart_does_not_save_the_shops_own()
    {
        var f = new Fake { Filter = PlaygroundFilters.DropSecretUrl };
        var flow = new ShopFlow(f);
        flow.Begin();
        flow.Begin();
        flow.Abandon();
        Assert.Equal((Func<BugseeNetworkEventInfo, BugseeNetworkEventInfo?>)PlaygroundFilters.DropSecretUrl, f.Filter);
    }

    [Fact]
    public void Begin_starts_the_checkout_transaction_and_installs_the_password_filter()
    {
        var f = new Fake();
        var flow = new ShopFlow(f);
        flow.Begin();
        Assert.Equal("checkout", f.TransactionName);
        Assert.Equal("shop.flow", f.Transaction!.Operation);
        var redacted = f.Filter!(new BugseeNetworkEventInfo("1") { Body = "{\"password\":\"x\"}" })!;
        Assert.Equal("{\"password\":\"***\"}", redacted.Body);
    }

    [Fact]
    public void Each_step_is_a_child_span_and_entering_the_next_finishes_the_previous_ok()
    {
        var f = new Fake();
        var flow = new ShopFlow(f);
        flow.Begin();
        flow.EnterStep(ShopStep.SignIn);
        flow.EnterStep(ShopStep.Products);
        flow.EnterStep(ShopStep.Product);
        Assert.Equal(new[] { "shop.signin", "shop.products", "shop.product" }, f.Transaction!.Children.Select(c => c.Operation));
        Assert.True(f.Transaction.Children[0].IsFinished);
        Assert.Equal(BugseeSpanStatus.Ok, f.Transaction.Children[1].Status);
        Assert.False(f.Transaction.Children[2].IsFinished);
    }

    [Fact]
    public void Entering_the_same_step_twice_does_not_open_a_second_span()
    {
        var f = new Fake();
        var flow = new ShopFlow(f);
        flow.Begin();
        flow.EnterStep(ShopStep.Products);
        flow.EnterStep(ShopStep.Products);
        Assert.Single(f.Transaction!.Children);
    }

    [Fact]
    public void Remember_me_sets_the_user_identifier_otherwise_not()
    {
        var f = new Fake();
        var flow = new ShopFlow(f);
        flow.Begin();
        flow.SignedIn("jane@example.com", remember: false);
        Assert.Equal("unset", f.User);
        flow.SignedIn("jane@example.com", remember: true);
        Assert.Equal("jane@example.com", f.User);
    }

    [Fact]
    public void Refresh_adds_a_breadcrumb_and_a_view_records_the_product_viewed_event()
    {
        var f = new Fake();
        var flow = new ShopFlow(f);
        flow.Begin();
        flow.ProductsRefreshed();
        flow.ProductViewed(Mug);
        Assert.Equal(("Products refreshed", "shop"), f.Crumbs.Single());
        var ev = f.Events.Single();
        Assert.Equal("product_viewed", ev.Name);
        Assert.Equal("p1", ev.Data!["id"]);
    }

    [Fact]
    public void Add_to_cart_sets_the_cart_items_attribute_to_the_count()
    {
        var f = new Fake();
        var flow = new ShopFlow(f);
        flow.Begin();
        flow.AddToCart(Mug);
        flow.AddToCart(Mug);
        Assert.Equal(2, f.Attributes["cart_items"]);
        Assert.Equal(2, flow.Cart.Count);
    }

    [Fact]
    public async Task A_failed_load_is_logged_as_a_handled_exception_in_the_products_domain()
    {
        var f = new Fake();
        var flow = new ShopFlow(f);
        flow.Begin();
        var error = new ShopHttpException("Loading products", 500);
        await flow.ProductsFailedAsync(error);
        Assert.Same(error, f.Logged.Single().Error);
        Assert.Equal("shop.products", f.Logged.Single().Domain);
    }

    [Fact]
    public async Task Pay_success_finishes_the_step_and_the_transaction_ok_and_empties_the_cart()
    {
        var f = new Fake();
        var flow = new ShopFlow(f);
        flow.Begin();
        flow.AddToCart(Mug);
        flow.EnterStep(ShopStep.Checkout);
        var result = await flow.CompletePaymentAsync(ShopPayment.Success);
        Assert.Equal(ShopPayResult.Paid, result);
        Assert.Equal(BugseeSpanStatus.Ok, f.Transaction!.Status);
        Assert.Equal(BugseeSpanStatus.Ok, f.Transaction.Children.Single().Status);
        Assert.Empty(f.Logged);
        Assert.Equal(0, flow.Cart.Count);
        Assert.Null(f.Filter);
    }

    [Fact]
    public async Task Pay_declined_logs_the_exception_in_the_payment_domain_and_ends_the_transaction_with_error()
    {
        var f = new Fake();
        var flow = new ShopFlow(f);
        flow.Begin();
        flow.EnterStep(ShopStep.Checkout);
        var result = await flow.CompletePaymentAsync(ShopPayment.Declined);
        Assert.Equal(ShopPayResult.Declined, result);
        var logged = f.Logged.Single();
        Assert.IsType<ShopPaymentDeclinedException>(logged.Error);
        Assert.Contains("402", logged.Error.Message);
        Assert.Equal("shop.payment", logged.Domain);
        Assert.NotNull(logged.Tag);
        Assert.Equal("shop.payment", logged.Tag!.Domain);
        Assert.Equal(new[] { "shop", "payment-declined" }, logged.Tag.Labels);
        Assert.Equal(BugseeSeverityLevel.High, logged.Tag.Severity);
        Assert.Equal(BugseeSpanStatus.Error, f.Transaction!.Status);
        Assert.Equal(BugseeSpanStatus.Error, f.Transaction.Children.Single().Status);
    }

    [Fact]
    public async Task Pay_bug_logs_nothing_and_leaves_the_transaction_open_for_the_crash()
    {
        var f = new Fake();
        var flow = new ShopFlow(f);
        flow.Begin();
        flow.EnterStep(ShopStep.Checkout);
        var result = await flow.CompletePaymentAsync(ShopPayment.Bug);
        Assert.Equal(ShopPayResult.Crash, result);
        Assert.Empty(f.Logged);
        Assert.False(f.Transaction!.IsFinished);
        Assert.Contains(f.Crumbs, c => c.Message.Contains("Pay"));
    }

    [Fact]
    public void Abandon_cancels_the_open_spans_removes_the_filter_and_is_idempotent()
    {
        var f = new Fake();
        var flow = new ShopFlow(f);
        flow.Begin();
        flow.EnterStep(ShopStep.Products);
        flow.Abandon();
        flow.Abandon();
        Assert.Equal(BugseeSpanStatus.Cancelled, f.Transaction!.Status);
        Assert.Equal(BugseeSpanStatus.Cancelled, f.Transaction.Children.Single().Status);
        Assert.Null(f.Filter);
    }

    [Fact]
    public void Begin_again_abandons_the_previous_run_and_resets_the_cart()
    {
        var f = new Fake();
        var flow = new ShopFlow(f);
        flow.Begin();
        var first = f.Transaction!;
        flow.AddToCart(Mug);
        flow.Begin();
        Assert.Equal(BugseeSpanStatus.Cancelled, first.Status);
        Assert.NotSame(first, f.Transaction);
        Assert.Equal(0, flow.Cart.Count);
    }

    [Fact]
    public void Every_step_has_a_what_bugsee_captured_note_naming_the_calls()
    {
        foreach (var step in Enum.GetValues<ShopStep>())
        {
            Assert.False(string.IsNullOrWhiteSpace(ShopNotes.For(step)));
        }
        Assert.Contains("***", ShopNotes.For(ShopStep.SignIn));
        Assert.Contains("product_viewed", ShopNotes.For(ShopStep.Products));
        Assert.Contains("cart_items", ShopNotes.For(ShopStep.Product));
        Assert.Contains("reopen the app", ShopNotes.For(ShopStep.Checkout));
    }
}
