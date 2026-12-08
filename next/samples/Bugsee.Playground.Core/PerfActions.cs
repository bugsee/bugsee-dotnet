namespace Bugsee.Playground.Core;

/// <summary>The actions of the Perf tab. Spans need <c>PerformanceEnabled = true</c> in the launch options; without it the calls return no-op spans.</summary>
public static class PerfActions
{
    public static readonly ActionDescriptor StartTransaction = new("perf.transaction.start", "Start transaction",
        "var tx = Bugsee.StartTransaction(\"checkout\", \"pg.checkout\", new Dictionary<string, object> { { \"cart\", 3 } })",
        "A transaction row in Performance once finished (needs PerformanceEnabled).");
    public static readonly ActionDescriptor StartSpan = new("perf.span.start", "Start span",
        "var s = Bugsee.StartSpan(\"pg.db\", \"select\")",
        "A span that is a child of the active span (per thread); a no-op span when performance is off.");
    public static readonly ActionDescriptor GetActive = new("perf.span.active", "Get active span",
        "Bugsee.GetActiveSpan()?.Operation",
        "The operation of the current span, or null when none is active.");
    public static readonly ActionDescriptor StartChild = new("perf.span.child", "Start child span",
        "var c = tx.StartChild(\"pg.step\", \"pay\")",
        "A nested span under the transaction in the span tree.");
    public static readonly ActionDescriptor SetName = new("perf.span.set-name", "Set span name",
        "span.SetName(\"pay\")",
        "The span's Name reads pay.");
    public static readonly ActionDescriptor SetDescription = new("perf.span.set-description", "Set span description",
        "span.SetDescription(\"charge card\")",
        "The span's Description reads charge card.");
    public static readonly ActionDescriptor SetAttribute = new("perf.span.set-attribute", "Set span attribute",
        "span.SetAttribute(\"k\", \"v\")",
        "The attribute k=v is on the span in the report.");
    public static readonly ActionDescriptor SetStatus = new("perf.span.set-status", "Set span status (Error)",
        "span.SetStatus(BugseeSpanStatus.Error)",
        "The span shows status Error once finished.");
    public static readonly ActionDescriptor Inspect = new("perf.span.inspect", "Inspect span",
        "$\"{span.Name} / {span.Operation} / {span.Description} / finished={span.IsFinished}\"",
        "The current span's name, operation, description and IsFinished.");
    public static readonly ActionDescriptor Finish = new("perf.span.finish", "Finish span",
        "span.Finish(BugseeSpanStatus.Ok)",
        "IsFinished becomes True and the span's duration is fixed.");
    public static readonly ActionDescriptor Checkout = new("perf.checkout", "Fake checkout (about 1.2 s)",
        "using var tx = Bugsee.StartTransaction(\"checkout\", \"pg.checkout\"); four children: cart, address, payment, confirm",
        "A checkout transaction of about 1.2 s with four child spans, all Ok.");
    public static readonly ActionDescriptor CheckoutFails = new("perf.checkout-fails", "Fake checkout that fails at payment",
        "same as the checkout, payment child and transaction finished with BugseeSpanStatus.Error",
        "A transaction with Error status that stops after the payment child; no confirm span.");
    public static readonly ActionDescriptor HttpSpan = new("perf.span.http", "Span around an HttpClient call",
        "using var s = Bugsee.StartSpan(\"http\", \"GET /get\"); await http.GetAsync(api.Url(\"/get\"))",
        "An http span whose time covers one GET row in Network.");
    public static readonly ActionDescriptor NestedHttpSpans = new("perf.span.http-nested", "Nested spans around two calls",
        "tx = StartTransaction(\"pg.http-flow\"); tx.StartChild(\"http\") around GET /get, then POST /post",
        "A transaction with two http child spans, each matching a Network row.");
    public static readonly ActionDescriptor SlowRender = new("perf.slow-render", "Slow render (blocks UI 800 ms)",
        "using var s = Bugsee.StartSpan(\"pg.render\"); Thread.Sleep(800)  // on the UI thread",
        "A pg.render span of about 800 ms and, depending on the SDK, a frozen-frame or hang signal.");

    public static IReadOnlyList<ActionDescriptor> All { get; } = new[]
    {
        StartTransaction, StartSpan, GetActive, StartChild, SetName, SetDescription, SetAttribute, SetStatus, Inspect, Finish,
        Checkout, CheckoutFails, HttpSpan, NestedHttpSpans, SlowRender,
    };
}
