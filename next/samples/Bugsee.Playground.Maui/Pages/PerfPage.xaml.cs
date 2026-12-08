using Bugsee.Playground.Core;
using BugseePlayground.Ui;
using BugseePlugin;

namespace BugseePlayground;

using Bugsee = BugseePlugin.Bugsee;

/// <summary>Transactions and spans. The checkout flow is <see cref="CheckoutRunner"/> in Bugsee.Playground.Core (unit tested with a fake span).</summary>
public partial class PerfPage : ContentPage
{
    private readonly DemoApi _api = DemoApi.Shared;
    private IBugseeTransaction? _transaction;
    private IBugseeSpan? _span;

    public PerfPage()
    {
        InitializeComponent();
        BuildScenarios();
        BuildManual();
        BuildHttp();
    }

    private ActionButton Button(ActionDescriptor d) => new(d, Result.Log);

    private void BuildScenarios()
    {
        ScenarioSection.Add(Button(PerfActions.Checkout).ReturnsAsync(() => RunCheckoutAsync(-1)));
        ScenarioSection.Add(Button(PerfActions.CheckoutFails).ReturnsAsync(() => RunCheckoutAsync(2)));
        ScenarioSection.Add(Button(PerfActions.SlowRender).Returns(() =>
        {
            using var span = Bugsee.StartSpan("pg.render", "slow render");
            Thread.Sleep(CheckoutPlan.SlowRender);
            return "UI thread blocked for " + (int)CheckoutPlan.SlowRender.TotalMilliseconds + " ms";
        }));
    }

    private static async Task<string> RunCheckoutAsync(int failAtStep)
    {
        using var tx = Bugsee.StartTransaction(CheckoutPlan.TransactionName, CheckoutPlan.TransactionOperation, new Dictionary<string, object> { { "cart", 3 } });
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var ok = await CheckoutRunner.RunAsync(tx, Task.Delay, failAtStep);
        return (ok ? "Ok" : "Error") + " after " + watch.ElapsedMilliseconds + " ms";
    }

    private void BuildManual()
    {
        ManualSection.Add(Button(PerfActions.StartTransaction).Returns(() =>
        {
            _transaction = Bugsee.StartTransaction("checkout", "pg.checkout", new Dictionary<string, object> { { "cart", 3 } });
            _span = _transaction;
            return Describe(_span);
        }));
        ManualSection.Add(Button(PerfActions.StartSpan).Returns(() =>
        {
            _span = Bugsee.StartSpan("pg.db", "select");
            return Describe(_span);
        }));
        ManualSection.Add(Button(PerfActions.GetActive).Returns(() => Bugsee.GetActiveSpan()?.Operation ?? "null"));
        ManualSection.Add(Button(PerfActions.StartChild).Returns(() =>
        {
            var parent = _span ?? _transaction ?? throw new InvalidOperationException("Start a transaction or a span first.");
            _span = parent.StartChild("pg.step", "pay");
            return Describe(_span);
        }));
        ManualSection.Add(Button(PerfActions.SetName).Returns(() => Describe(Current().SetName("pay"))));
        ManualSection.Add(Button(PerfActions.SetDescription).Returns(() => Describe(Current().SetDescription("charge card"))));
        ManualSection.Add(Button(PerfActions.SetAttribute).Returns(() => Describe(Current().SetAttribute("k", "v"))));
        ManualSection.Add(Button(PerfActions.SetStatus).Returns(() => Describe(Current().SetStatus(BugseeSpanStatus.Error))));
        ManualSection.Add(Button(PerfActions.Inspect).Returns(() => Describe(Current())));
        ManualSection.Add(Button(PerfActions.Finish).Returns(() =>
        {
            var span = Current();
            span.Finish(BugseeSpanStatus.Ok);
            var text = Describe(span);
            _span = ReferenceEquals(span, _transaction) ? null : _transaction is { IsFinished: false } ? _transaction : null;
            return text;
        }));
    }

    private IBugseeSpan Current() => _span ?? throw new InvalidOperationException("No current span: start a transaction or a span first.");

    private static string Describe(IBugseeSpan span) =>
        $"{span.Name ?? "(no name)"} / {span.Operation} / {span.Description ?? "(no description)"} / finished={span.IsFinished}";

    private void BuildHttp()
    {
        HttpSection.Add(Button(PerfActions.HttpSpan).ReturnsAsync(async () =>
        {
            using var http = new HttpClient(Bugsee.GetHttpMessageHandler(_api.CreateInnerHandler()));
            using var span = Bugsee.StartSpan("http", "GET /get");
            using var r = await http.GetAsync(_api.Url("/get"));
            span.Finish(r.IsSuccessStatusCode ? BugseeSpanStatus.Ok : BugseeSpanStatus.Error);
            return (int)r.StatusCode;
        }));
        HttpSection.Add(Button(PerfActions.NestedHttpSpans).ReturnsAsync(async () =>
        {
            using var http = new HttpClient(Bugsee.GetHttpMessageHandler(_api.CreateInnerHandler()));
            using var tx = Bugsee.StartTransaction("pg.http-flow", "pg.http");
            var codes = new List<int>();
            var get = tx.StartChild("http", "GET /get");
            using (var r = await http.GetAsync(_api.Url("/get")))
            {
                codes.Add((int)r.StatusCode);
            }
            get.Finish(BugseeSpanStatus.Ok);
            var post = tx.StartChild("http", "POST /post");
            using (var r = await http.PostAsync(_api.Url("/post"), new StringContent("{\"n\":1}", System.Text.Encoding.UTF8, "application/json")))
            {
                codes.Add((int)r.StatusCode);
            }
            post.Finish(BugseeSpanStatus.Ok);
            tx.Finish(BugseeSpanStatus.Ok);
            return string.Join(", ", codes);
        }));
    }
}
