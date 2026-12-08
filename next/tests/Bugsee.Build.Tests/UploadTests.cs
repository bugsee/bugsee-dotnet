using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Bugsee.Build.Discovery;
using Bugsee.Build.Safety;
using Bugsee.Build.Upload;
using Xunit;

namespace Bugsee.Build.Tests;

public class EndpointAndTokenPolicyTests
{
    [Theory]
    [InlineData("https://upload.example.invalid")]
    [InlineData("https://upload.example.invalid/proxy-prefix")]
    [InlineData("http://127.0.0.1:9")]
    [InlineData("http://localhost:9/x")]
    [InlineData("http://[::1]:9")]
    public void Acceptable_endpoints_parse(string url) => Assert.NotNull(EndpointPolicy.Parse(url).Endpoint);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not a url")]
    [InlineData("ftp://upload.example.invalid")]
    [InlineData("https://upload.example.invalid/v2")]       // the CLI adds the version itself (workbook 16.11)
    [InlineData("https://upload.example.invalid/api/V2/")]
    [InlineData("https://user:pass@upload.example.invalid")] // credentials never ride in a URL
    [InlineData("https://upload.example.invalid/?t=abc")]
    [InlineData("https://upload.example.invalid/#frag")]
    [InlineData("http://upload.example.com")]               // a token over plain http to a live host
    public void Unacceptable_endpoints_are_refused_with_a_message_that_echoes_nothing(string? url)
    {
        var check = EndpointPolicy.Parse(url);
        Assert.Null(check.Endpoint);
        Assert.False(string.IsNullOrEmpty(check.Refusal));
        if (!string.IsNullOrEmpty(url)) Assert.DoesNotContain(url, check.Refusal!, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("https://upload.example.invalid", true)]
    [InlineData("https://localhost", true)]
    [InlineData("https://a.localhost", true)]
    [InlineData("http://127.5.5.5", true)]
    [InlineData("https://api.example.com", false)]
    [InlineData("https://invalid.example.com", false)]
    [InlineData("https://127.0.0.1.example.com", false)]
    public void Dead_endpoint_detection(string url, bool dead) => Assert.Equal(dead, EndpointPolicy.IsDead(url));

    [Theory]
    [InlineData(null, "Missing")]
    [InlineData("", "Missing")]
    [InlineData("   ", "Missing")]
    [InlineData("placeholder-token", "Placeholder")]
    [InlineData("YOUR_TOKEN_HERE", "Placeholder")]
    [InlineData("<token>", "Placeholder")]
    [InlineData("$(BugseeToken)", "Placeholder")]
    [InlineData("aaaaaaaaaaaaaaaa", "Placeholder")]
    [InlineData("k9Qz-71xLm0pTr3VbWd8", "Present")]
    public void Token_classification(string? token, string expected) =>
        Assert.Equal(expected, TokenPolicy.Classify(new Secret(token)).ToString());

    [Fact]
    public void A_secret_never_prints_itself()
    {
        var s = new Secret(Fake.Token);
        Assert.DoesNotContain(Fake.Token, s.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(Fake.Token, $"{s}", StringComparison.Ordinal);
        Assert.Equal("[secret]", s.ToString());
    }

    [Fact]
    public void An_empty_variable_stays_unset_for_the_tool()
    {
        // Workbook 16.11: an empty token variable stays unset; it must not become a present empty token.
        var env = new DictionaryEnvironment().Set("BUGSEE_APP_TOKEN", "").Set("OTHER", "  ");
        Assert.Null(env.Get("BUGSEE_APP_TOKEN"));
        Assert.Null(env.Get("OTHER"));
        Assert.True(new Secret(env.Get("BUGSEE_APP_TOKEN")).IsMissing);
    }
}

public class HttpTransportTests
{
    private static readonly HttpContract Contract = new("/test-route/files", "file", "X-Test-Auth", "Bearer", "kind", "debug_id");

    private static UploadItem Item(TempDir t, string name = "App.pdb", string content = "PDBDATA", string? type = "pdb-type") =>
        new(SymbolKind.ManagedPdb, t.WriteText(name, content), name, content.Length, "11111111-2222-3333-4444-555555555555", false, type);

    private static async Task<(UploadOutcome Outcome, FakeHandler Handler, NoDelay Delay)> Run(
        FakeHandler handler, UploadItem item, RetryPolicy? retry = null, TimeSpan? attemptTimeout = null, CancellationToken? overall = null)
    {
        var delay = new NoDelay();
        var transport = new HttpUploadTransport(handler, new Uri(Fake.Endpoint), new Secret(Fake.Token), Contract);
        var runner = new UploadRunner(transport, retry ?? new RetryPolicy(3), attemptTimeout ?? TimeSpan.FromSeconds(30), delay, () => 0.5);
        var outcome = await runner.RunAsync(item, overall ?? CancellationToken.None);
        return (outcome, handler, delay);
    }

    [Fact]
    public async Task Request_construction_url_header_and_multipart_body()
    {
        using var t = new TempDir();
        var item = Item(t);
        var (outcome, handler, _) = await Run(new FakeHandler().Respond(HttpStatusCode.OK), item);

        Assert.Equal(UploadStatus.Uploaded, outcome.Status);
        var req = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Post, req.Method);
        Assert.Equal("https://upload.example.invalid/test-route/files", req.Url);
        Assert.Equal("Bearer " + Fake.Token, req.Headers["X-Test-Auth"]);
        Assert.StartsWith("multipart/form-data", req.ContentType, StringComparison.Ordinal);
        var body = Encoding.UTF8.GetString(req.Body);
        Assert.Contains("name=file; filename=App.pdb", body.Replace("\"", ""), StringComparison.Ordinal);
        Assert.Contains("PDBDATA", body, StringComparison.Ordinal);
        Assert.Contains("name=kind", body.Replace("\"", ""), StringComparison.Ordinal);
        Assert.Contains("pdb-type", body, StringComparison.Ordinal);
        Assert.Contains("11111111-2222-3333-4444-555555555555", body, StringComparison.Ordinal);
        // The credential is in the header only.
        Assert.DoesNotContain(Fake.Token, req.Url, StringComparison.Ordinal);
        Assert.DoesNotContain(Fake.Token, body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_filename_is_the_leaf_only_never_a_path()
    {
        using var t = new TempDir();
        var path = t.WriteText("deep/dir/App.pdb", "X");
        var item = new UploadItem(SymbolKind.ManagedPdb, path, "App.pdb", 1, null, false, null);
        var (_, handler, _) = await Run(new FakeHandler().Respond(HttpStatusCode.OK), item);
        var body = Encoding.UTF8.GetString(handler.Requests[0].Body);
        Assert.DoesNotContain(t.Path, body, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/p", "https://h.example.invalid", "https://h.example.invalid/p")]
    [InlineData("p", "https://h.example.invalid/", "https://h.example.invalid/p")]
    [InlineData("/p", "https://h.example.invalid/proxy/", "https://h.example.invalid/proxy/p")]
    public void Url_building_joins_endpoint_prefix_and_route(string route, string endpoint, string expected) =>
        Assert.Equal(expected, HttpUploadTransport.BuildUrl(new Uri(endpoint), route));

    [Fact]
    public async Task Auth_rejection_is_final_after_one_attempt()
    {
        using var t = new TempDir();
        var (o, h, d) = await Run(new FakeHandler().Respond(HttpStatusCode.Unauthorized), Item(t));
        Assert.Equal(UploadStatus.AuthRejected, o.Status);
        Assert.Equal(1, o.Attempts);
        Assert.Single(h.Requests);
        Assert.Empty(d.Delays);
    }

    [Fact]
    public async Task Transient_failures_retry_with_exponential_backoff_then_succeed()
    {
        using var t = new TempDir();
        var handler = new FakeHandler().Respond(HttpStatusCode.ServiceUnavailable).Respond(HttpStatusCode.BadGateway).Respond(HttpStatusCode.OK);
        var (o, h, d) = await Run(handler, Item(t));
        Assert.Equal(UploadStatus.Uploaded, o.Status);
        Assert.Equal(3, o.Attempts);
        Assert.Equal(new[] { TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2) }, d.Delays); // jitter source fixed at 0.5 = neutral
        Assert.Equal(3, h.Requests.Count);
    }

    [Fact]
    public async Task Transient_failures_give_up_after_the_attempt_limit()
    {
        using var t = new TempDir();
        var handler = new FakeHandler().Respond(HttpStatusCode.InternalServerError).Respond(HttpStatusCode.InternalServerError).Respond(HttpStatusCode.InternalServerError).Respond(HttpStatusCode.OK);
        var (o, h, _) = await Run(handler, Item(t));
        Assert.Equal(UploadStatus.TransientExhausted, o.Status);
        Assert.Equal(3, h.Requests.Count); // the fourth scripted OK was never asked for
        Assert.Equal(500, o.HttpStatus);
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.UnprocessableEntity)]
    [InlineData(HttpStatusCode.Found)]
    public async Task Other_4xx_and_redirects_are_permanent_and_not_retried(HttpStatusCode code)
    {
        using var t = new TempDir();
        var (o, h, _) = await Run(new FakeHandler().Respond(code).Respond(HttpStatusCode.OK), Item(t));
        Assert.Equal(UploadStatus.RejectedPermanent, o.Status);
        Assert.Single(h.Requests);
    }

    [Fact]
    public async Task Too_large_is_reported_as_such_and_not_retried()
    {
        using var t = new TempDir();
        var (o, h, _) = await Run(new FakeHandler().Respond(HttpStatusCode.RequestEntityTooLarge), Item(t));
        Assert.Equal(UploadStatus.TooLarge, o.Status);
        Assert.Single(h.Requests);
    }

    [Fact]
    public async Task Retry_after_is_honoured_but_capped()
    {
        using var t = new TempDir();
        var handler = new FakeHandler()
            .Respond((HttpStatusCode)429, r => r.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(7)))
            .Respond(HttpStatusCode.ServiceUnavailable, r => r.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromHours(5)))
            .Respond(HttpStatusCode.OK);
        var (o, _, d) = await Run(handler, Item(t));
        Assert.Equal(UploadStatus.Uploaded, o.Status);
        Assert.Equal(new[] { TimeSpan.FromSeconds(7), TimeSpan.FromSeconds(30) }, d.Delays);
    }

    [Fact]
    public async Task A_network_fault_is_transient_and_its_message_never_reaches_the_summary()
    {
        using var t = new TempDir();
        var leak = new HttpRequestException("connect failed to " + Fake.Token);
        var (o, _, _) = await Run(new FakeHandler().Throw(leak).Throw(leak).Throw(leak), Item(t));
        Assert.Equal(UploadStatus.TransientExhausted, o.Status);
        Assert.DoesNotContain(Fake.Token, o.Summary, StringComparison.Ordinal);
        Assert.Contains("HttpRequestException", o.Summary, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_attempt_that_hangs_times_out_and_is_retried()
    {
        using var t = new TempDir();
        var handler = new FakeHandler()
            .Run(async (_, ct) => { await Task.Delay(Timeout.Infinite, ct); return new HttpResponseMessage(HttpStatusCode.OK); })
            .Respond(HttpStatusCode.OK);
        var (o, h, _) = await Run(handler, Item(t), attemptTimeout: TimeSpan.FromMilliseconds(100));
        Assert.Equal(UploadStatus.Uploaded, o.Status);
        Assert.Equal(2, o.Attempts);
        Assert.Equal(2, h.Requests.Count);
    }

    [Fact]
    public async Task The_overall_budget_stops_the_run()
    {
        using var t = new TempDir();
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(150));
        var handler = new FakeHandler().Run(async (_, ct) => { await Task.Delay(Timeout.Infinite, ct); return new HttpResponseMessage(HttpStatusCode.OK); });
        var (o, _, _) = await Run(handler, Item(t), attemptTimeout: TimeSpan.FromSeconds(30), overall: cts.Token);
        Assert.Equal(UploadStatus.TimedOut, o.Status);
    }

    [Fact]
    public async Task A_directory_item_is_contract_open_not_improvised()
    {
        using var t = new TempDir();
        var dir = t.Combine("App.dSYM");
        Directory.CreateDirectory(dir);
        var item = new UploadItem(SymbolKind.AppleDsym, dir, "App.dSYM", 1, null, true, "x");
        var (o, h, _) = await Run(new FakeHandler(), item);
        Assert.Equal(UploadStatus.ContractOpen, o.Status);
        Assert.Empty(h.Requests);
    }

    [Fact]
    public async Task A_file_that_vanished_is_a_file_error_not_a_crash()
    {
        using var t = new TempDir();
        var item = new UploadItem(SymbolKind.ManagedPdb, t.Combine("gone.pdb"), "gone.pdb", 1, null, false, null);
        var (o, h, _) = await Run(new FakeHandler(), item);
        Assert.Equal(UploadStatus.FileError, o.Status);
        Assert.Empty(h.Requests);
    }

    [Fact]
    public async Task The_body_of_a_response_is_never_read_into_the_outcome()
    {
        using var t = new TempDir();
        var handler = new FakeHandler().Respond(HttpStatusCode.BadRequest, r => r.Content = new StringContent("echo " + Fake.Token));
        var (o, _, _) = await Run(handler, Item(t));
        Assert.DoesNotContain(Fake.Token, o.Summary, StringComparison.Ordinal);
    }

    [Fact]
    public void The_production_handler_does_not_follow_redirects()
    {
        // A custom credential header is not stripped on redirect by .NET: following one would send the token elsewhere.
        var handler = Assert.IsType<SocketsHttpHandler>(HttpTransportFactory.CreateHandler());
        Assert.False(handler.AllowAutoRedirect);
        handler.Dispose();
    }
}

public class CliTransportTests
{
    private static UploadItem Item(TempDir t, string? type = "tp") => new(SymbolKind.AndroidMapping, t.WriteText("mapping.txt", "x"), "mapping.txt", 1, null, false, type);
    private static readonly CliContract Contract = new("bugsee-cli", "FAKE_TOKEN_VAR", "FAKE_ENDPOINT_VAR");

    [Fact]
    public async Task The_command_line_is_exactly_the_workbook_form_and_the_token_is_in_the_environment_only()
    {
        using var t = new TempDir();
        var runner = new FakeRunner();
        var transport = new CliUploadTransport(runner, Contract, new Uri(Fake.Endpoint), new Secret(Fake.Token));
        var item = Item(t);

        var result = await transport.AttemptAsync(item, CancellationToken.None);

        Assert.Equal(AttemptKind.Success, result.Kind);
        var spec = Assert.Single(runner.Specs);
        Assert.Equal(new[] { "debug-files", "upload", "--type", "tp", item.Path }, spec.Arguments);
        Assert.DoesNotContain(spec.Arguments, a => a.Contains(Fake.Token, StringComparison.Ordinal));
        Assert.Equal(Fake.Token, spec.Environment["FAKE_TOKEN_VAR"]);
        Assert.Equal(Fake.Endpoint, spec.Environment["FAKE_ENDPOINT_VAR"]);
        Assert.DoesNotContain("/v2", spec.Environment["FAKE_ENDPOINT_VAR"], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Missing_contract_pieces_are_contract_open_and_spawn_nothing()
    {
        using var t = new TempDir();
        var runner = new FakeRunner();
        var noNames = new CliUploadTransport(runner, new CliContract("c", null, null), new Uri(Fake.Endpoint), new Secret(Fake.Token));
        Assert.Equal(AttemptKind.ContractOpen, (await noNames.AttemptAsync(Item(t), CancellationToken.None)).Kind);
        var noType = new CliUploadTransport(runner, Contract, new Uri(Fake.Endpoint), new Secret(Fake.Token));
        Assert.Equal(AttemptKind.ContractOpen, (await noType.AttemptAsync(Item(t, type: null), CancellationToken.None)).Kind);
        Assert.Empty(runner.Specs);
    }

    [Fact]
    public async Task A_nonzero_exit_or_a_failed_start_is_final_not_retried()
    {
        using var t = new TempDir();
        var runner = new FakeRunner { Result = _ => new ProcessRunResult(true, 3) };
        var transport = new CliUploadTransport(runner, Contract, new Uri(Fake.Endpoint), new Secret(Fake.Token));
        var run = new UploadRunner(transport, new RetryPolicy(3), TimeSpan.FromSeconds(5), new NoDelay());
        var o = await run.RunAsync(Item(t), CancellationToken.None);
        Assert.Equal(UploadStatus.RejectedPermanent, o.Status);
        Assert.Single(runner.Specs);
        Assert.Contains("code 3", o.Summary, StringComparison.Ordinal);

        runner.Result = _ => new ProcessRunResult(false, -1);
        var o2 = await run.RunAsync(Item(t), CancellationToken.None);
        Assert.Equal(UploadStatus.RejectedPermanent, o2.Status);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("https://api.example.com")]
    [InlineData("https://127.0.0.1.example.com")]
    public async Task The_guard_refuses_to_spawn_for_a_missing_or_live_endpoint(string? endpoint)
    {
        // Workbook 10.6.3a: anything that spawns the upload CLI with a missing or non-loopback endpoint fails.
        var inner = new FakeRunner();
        var guarded = new GuardedProcessRunner(inner, deadEndpointsOnly: true);
        var r = await guarded.RunAsync(new ProcessSpec("x", Array.Empty<string>(), new Dictionary<string, string>(), endpoint), CancellationToken.None);
        Assert.False(r.Started);
        Assert.Empty(inner.Specs);
    }

    [Theory]
    [InlineData("https://upload.example.invalid")]
    [InlineData("http://127.0.0.1:9")]
    public async Task The_guard_lets_a_dead_endpoint_through(string endpoint)
    {
        var inner = new FakeRunner();
        var guarded = new GuardedProcessRunner(inner, true);
        var r = await guarded.RunAsync(new ProcessSpec("x", Array.Empty<string>(), new Dictionary<string, string>(), endpoint), CancellationToken.None);
        Assert.True(r.Started);
        Assert.Single(inner.Specs);
    }

    [Fact]
    public async Task The_real_runner_runs_a_harmless_process_and_reports_exit_codes_and_missing_executables()
    {
        var dotnet = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet";
        var runner = new SystemProcessRunner();
        var ok = await runner.RunAsync(new ProcessSpec(dotnet, new[] { "--version" }, new Dictionary<string, string> { ["BUGSEE_FAKE"] = "1" }, null), CancellationToken.None);
        Assert.True(ok.Started);
        Assert.Equal(0, ok.ExitCode);
        var bad = await runner.RunAsync(new ProcessSpec(dotnet, new[] { "no-such-command-bugsee" }, new Dictionary<string, string>(), null), CancellationToken.None);
        Assert.True(bad.Started);
        Assert.NotEqual(0, bad.ExitCode);
        var missing = await runner.RunAsync(new ProcessSpec("/nonexistent/bugsee-cli-fake", Array.Empty<string>(), new Dictionary<string, string>(), null), CancellationToken.None);
        Assert.False(missing.Started);
    }

    [Fact]
    public async Task The_real_runner_reports_the_exit_code_when_the_cli_exits_while_a_child_still_holds_its_output()
    {
        // A wrapper that exits while something it started keeps the redirected stdout open: the attempt is decided by
        // the wrapper's exit, not by end-of-file on a pipe it no longer owns (that wait would only end in a timeout,
        // after which the wrapper is gone and the retry runs beside the first uploader).
        if (OperatingSystem.IsWindows()) return;
        var runner = new SystemProcessRunner();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(4));
        var clock = System.Diagnostics.Stopwatch.StartNew();

        var r = await runner.RunAsync(new ProcessSpec("/bin/sh", new[] { "-c", "sleep 6 & exit 3" }, new Dictionary<string, string>(), null), cts.Token);

        Assert.True(r.Started);
        Assert.Equal(3, r.ExitCode);
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(3), "took " + clock.Elapsed);
    }
}
