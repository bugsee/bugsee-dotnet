using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Bugsee.Build.Discovery;
using Bugsee.Build.Safety;
using Bugsee.Build.Upload;
using Xunit;

namespace Bugsee.Build.Tests;

public class UploadServiceTests
{
    private static readonly CliContract Cli = new("bugsee-cli", "FAKE_TOKEN_VAR", "FAKE_ENDPOINT_VAR");
    private static readonly HttpContract Http = new("/test-route", "file", "X-Test-Auth");

    private static UploadRequest Request(TempDir t, string token, string? endpoint = Fake.Endpoint, bool dry = false,
        TransportKind transport = TransportKind.Cli, Dictionary<SymbolKind, string>? types = null, bool strict = false, bool allowEmpty = false,
        HttpContract? http = null, CliContract? cli = null, SymbolKind[]? kinds = null) =>
        new(new DiscoveryOptions(new[] { t.Path }, Array.Empty<string>(), new HashSet<SymbolKind>(kinds ?? new[] { SymbolKind.AndroidMapping })),
            dry, endpoint, new Secret(token), transport, cli ?? Cli, http ?? Http,
            types ?? new Dictionary<SymbolKind, string> { [SymbolKind.AndroidMapping] = "tp" },
            new RetryPolicy(3), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(30), allowEmpty, strict);

    private static UploadServices Services(FakeRunner? runner = null, FakeHandler? handler = null) => new()
    {
        ProcessRunner = new GuardedProcessRunner(runner ?? new FakeRunner(), true), // the guard is on for every test
        HttpHandlerFactory = () => handler ?? new FakeHandler(),
        Delayer = new NoDelay(),
        Random = () => 0.5,
    };

    private static TempDir WithMapping(params string[] extra)
    {
        var t = new TempDir();
        t.WriteText("out/mapping.txt", Builders.Mapping("id1"));
        foreach (var e in extra) t.WriteText(e, Builders.Mapping(e));
        return t;
    }

    [Fact]
    public async Task Happy_path_uploads_every_file_through_the_cli()
    {
        using var t = WithMapping("out2/mapping.txt");
        var runner = new FakeRunner();
        var log = new ListLog();
        var report = await UploadService.RunAsync(Request(t, Fake.Token), Services(runner), log, CancellationToken.None);
        Assert.Equal(ToolExit.Ok, report.Exit);
        Assert.Equal(2, runner.Specs.Count);
        Assert.All(report.Outcomes, o => Assert.Equal(UploadStatus.Uploaded, o.Status));
    }

    [Fact]
    public async Task Dry_run_lists_the_plan_and_needs_neither_token_nor_endpoint_and_sends_nothing()
    {
        using var t = WithMapping();
        var runner = new FakeRunner();
        var log = new ListLog();
        var report = await UploadService.RunAsync(Request(t, "", endpoint: null, dry: true), Services(runner), log, CancellationToken.None);
        Assert.Equal(ToolExit.Ok, report.Exit);
        Assert.Empty(runner.Specs);
        Assert.Contains("Would upload AndroidMapping 'mapping.txt'", log.All, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_missing_token_over_an_empty_root_is_one_skip_line_no_warning_and_exit_zero()
    {
        using var t = new TempDir();
        var log = new ListLog();
        var report = await UploadService.RunAsync(Request(t, ""), Services(), log, CancellationToken.None);
        Assert.Equal(ToolExit.Ok, report.Exit);
        Assert.Single(log.Lines);
        Assert.DoesNotContain(log.Lines, l => l.StartsWith("W:") || l.StartsWith("E:"));
        Assert.Contains("skipped", log.All, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_missing_token_over_a_root_with_a_stale_pdb_is_one_skip_line_no_warning_and_exit_zero()
    {
        using var t = new TempDir();
        t.WriteFile("out/App.dll", File.ReadAllBytes(Assemblies.Library.Dll));
        t.WriteFile("out/App.pdb", File.ReadAllBytes(Assemblies.Tests.Pdb));
        var log = new ListLog();
        var report = await UploadService.RunAsync(Request(t, "", kinds: new[] { SymbolKind.ManagedPdb }), Services(), log, CancellationToken.None);
        Assert.Equal(ToolExit.Ok, report.Exit);
        Assert.Single(log.Lines);
        Assert.DoesNotContain(log.Lines, l => l.StartsWith("W:") || l.StartsWith("E:"));
        Assert.Empty(report.Discovery.Skipped); // discovery never ran
    }

    [Fact]
    public async Task A_missing_token_logs_one_skip_line_and_sends_nothing()
    {
        using var t = WithMapping();
        var runner = new FakeRunner();
        var log = new ListLog();
        var report = await UploadService.RunAsync(Request(t, ""), Services(runner), log, CancellationToken.None);
        Assert.Equal(ToolExit.Ok, report.Exit);
        Assert.True(report.Skipped);
        Assert.Empty(runner.Specs);
        Assert.Single(log.Lines, l => l.Contains("skipped", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_placeholder_token_is_never_sent_to_a_live_endpoint()
    {
        // The guard-free path: nothing is contacted because the fake runner is the only thing that could be.
        using var t = WithMapping();
        var runner = new FakeRunner();
        var services = new UploadServices { ProcessRunner = runner, Delayer = new NoDelay() }; // no dead-endpoint guard here: policy alone must stop it
        var report = await UploadService.RunAsync(Request(t, "placeholder-token", endpoint: "https://api.example.com"), services, new ListLog(), CancellationToken.None);
        Assert.True(report.Skipped);
        Assert.Empty(runner.Specs);
    }

    [Fact]
    public async Task A_placeholder_token_with_a_dead_endpoint_is_allowed_for_ci_style_runs()
    {
        using var t = WithMapping();
        var runner = new FakeRunner();
        var report = await UploadService.RunAsync(Request(t, "placeholder-token"), Services(runner), new ListLog(), CancellationToken.None);
        Assert.False(report.Skipped);
        Assert.Single(runner.Specs);
    }

    [Fact]
    public async Task Strict_mode_turns_a_skip_into_a_refusal()
    {
        using var t = WithMapping();
        var report = await UploadService.RunAsync(Request(t, "", strict: true), Services(), new ListLog(), CancellationToken.None);
        Assert.Equal(ToolExit.Refused, report.Exit);
    }

    [Fact]
    public async Task A_bad_endpoint_is_refused_before_anything_is_sent()
    {
        using var t = WithMapping();
        var runner = new FakeRunner();
        var report = await UploadService.RunAsync(Request(t, Fake.Token, endpoint: "https://upload.example.invalid/v2"), Services(runner), new ListLog(), CancellationToken.None);
        Assert.Equal(ToolExit.Refused, report.Exit);
        Assert.Empty(runner.Specs);
    }

    [Fact]
    public async Task Unspecified_contract_pieces_refuse_the_run_instead_of_guessing()
    {
        using var t = WithMapping();
        var noCliNames = await UploadService.RunAsync(Request(t, Fake.Token, cli: new CliContract("x", null, null)), Services(), new ListLog(), CancellationToken.None);
        Assert.Equal(ToolExit.Refused, noCliNames.Exit);
        // Request() substitutes the default contract for null, so strip it explicitly.
        var raw = Request(t, Fake.Token, transport: TransportKind.Http) with { Http = null };
        var refused = await UploadService.RunAsync(raw, Services(), new ListLog(), CancellationToken.None);
        Assert.Equal(ToolExit.Refused, refused.Exit);
        var noType = await UploadService.RunAsync(Request(t, Fake.Token, types: new Dictionary<SymbolKind, string>()), Services(), new ListLog(), CancellationToken.None);
        Assert.Equal(ToolExit.Refused, noType.Exit);
    }

    [Fact]
    public async Task Auth_rejection_stops_the_remaining_uploads()
    {
        using var t = WithMapping("o2/mapping.txt", "o3/mapping.txt");
        var handler = new FakeHandler().Respond(HttpStatusCode.Forbidden).Respond(HttpStatusCode.OK).Respond(HttpStatusCode.OK);
        var log = new ListLog();
        var report = await UploadService.RunAsync(Request(t, Fake.Token, transport: TransportKind.Http), Services(handler: handler), log, CancellationToken.None);
        Assert.Equal(ToolExit.AuthRejected, report.Exit);
        Assert.Single(handler.Requests);
        Assert.Contains("remaining file(s) were not attempted", log.All, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Nothing_found_is_exit_3_unless_empty_is_allowed()
    {
        using var t = new TempDir();
        Assert.Equal(ToolExit.NothingFound, (await UploadService.RunAsync(Request(t, Fake.Token), Services(), new ListLog(), CancellationToken.None)).Exit);
        Assert.Equal(ToolExit.Ok, (await UploadService.RunAsync(Request(t, Fake.Token, allowEmpty: true), Services(), new ListLog(), CancellationToken.None)).Exit);
    }

    [Fact]
    public async Task The_exit_code_reflects_the_worst_outcome()
    {
        using var t = WithMapping("o2/mapping.txt");
        var handler = new FakeHandler().Respond(HttpStatusCode.OK).Respond(HttpStatusCode.BadRequest);
        var partial = await UploadService.RunAsync(Request(t, Fake.Token, transport: TransportKind.Http), Services(handler: handler), new ListLog(), CancellationToken.None);
        Assert.Equal(ToolExit.PartialFailure, partial.Exit);

        var big = new FakeHandler().Respond(HttpStatusCode.RequestEntityTooLarge).Respond(HttpStatusCode.OK);
        Assert.Equal(ToolExit.FileProblem, (await UploadService.RunAsync(Request(t, Fake.Token, transport: TransportKind.Http), Services(handler: big), new ListLog(), CancellationToken.None)).Exit);

        var flaky = new FakeHandler();
        for (var i = 0; i < 6; i++) flaky.Respond(HttpStatusCode.ServiceUnavailable);
        Assert.Equal(ToolExit.TransientExhausted, (await UploadService.RunAsync(Request(t, Fake.Token, transport: TransportKind.Http), Services(handler: flaky), new ListLog(), CancellationToken.None)).Exit);
    }

    // -------------------------------------------------------------------------- dropped files are a file problem (exit 7)

    private static UploadRequest WithDiscovery(UploadRequest r, DiscoveryOptions d) => r with { Discovery = d };

    [Fact]
    public async Task A_too_large_file_under_a_root_warns_and_exits_with_file_problem_even_when_others_upload()
    {
        using var t = WithMapping();
        t.WriteText("big/mapping.txt", Builders.Mapping("id1") + new string('x', 5000));
        var d = new DiscoveryOptions(new[] { t.Path }, Array.Empty<string>(), new HashSet<SymbolKind> { SymbolKind.AndroidMapping }, MaxFileBytes: 2000);
        var runner = new FakeRunner();
        var log = new ListLog();
        var report = await UploadService.RunAsync(WithDiscovery(Request(t, Fake.Token), d), Services(runner), log, CancellationToken.None);
        Assert.Equal(ToolExit.FileProblem, report.Exit);
        Assert.Single(runner.Specs); // the other file still uploaded
        Assert.Contains(log.Lines, l => l.StartsWith("W:") && l.Contains("TooLarge"));
    }

    [Fact]
    public async Task An_explicit_too_large_file_exits_with_file_problem_not_nothing_found()
    {
        using var t = WithMapping();
        var d = new DiscoveryOptions(Array.Empty<string>(), new[] { t.Combine("out", "mapping.txt") }, new HashSet<SymbolKind> { SymbolKind.AndroidMapping }, MaxFileBytes: 5);
        var report = await UploadService.RunAsync(WithDiscovery(Request(t, Fake.Token), d), Services(), new ListLog(), CancellationToken.None);
        Assert.Equal(ToolExit.FileProblem, report.Exit);
    }

    [Fact]
    public async Task A_stale_pdb_under_a_root_warns_and_exits_with_file_problem()
    {
        using var t = new TempDir();
        File.Copy(Assemblies.Library.Dll, t.Combine("App.dll"));
        File.Copy(Assemblies.Tests.Pdb, t.Combine("App.pdb"));
        var d = new DiscoveryOptions(new[] { t.Path }, Array.Empty<string>(), new HashSet<SymbolKind> { SymbolKind.ManagedPdb });
        var log = new ListLog();
        var report = await UploadService.RunAsync(WithDiscovery(Request(t, Fake.Token), d), Services(), log, CancellationToken.None);
        Assert.Equal(ToolExit.FileProblem, report.Exit);
        Assert.Contains(log.Lines, l => l.StartsWith("W:") && l.Contains("StalePdb"));
    }

    [Fact]
    public async Task A_dry_run_also_reports_file_problems()
    {
        using var t = WithMapping();
        t.WriteText("big/mapping.txt", Builders.Mapping("id1") + new string('x', 5000));
        var d = new DiscoveryOptions(new[] { t.Path }, Array.Empty<string>(), new HashSet<SymbolKind> { SymbolKind.AndroidMapping }, MaxFileBytes: 2000);
        var report = await UploadService.RunAsync(WithDiscovery(Request(t, "", dry: true), d), Services(), new ListLog(), CancellationToken.None);
        Assert.Equal(ToolExit.FileProblem, report.Exit);
    }

    // -------------------------------------------------------------------------- credentials never leak

    [Fact]
    public async Task The_token_appears_in_no_log_line_summary_or_exception_message_on_any_path()
    {
        var leakers = new Func<FakeHandler>[]
        {
            () => new FakeHandler().Respond(HttpStatusCode.OK),
            () => new FakeHandler().Respond(HttpStatusCode.Unauthorized),
            () => new FakeHandler().Respond(HttpStatusCode.BadRequest, r => r.Content = new StringContent(Fake.Token)),
            () => new FakeHandler().Throw(new HttpRequestException(Fake.Token)).Throw(new HttpRequestException(Fake.Token)).Throw(new HttpRequestException(Fake.Token)),
        };
        foreach (var make in leakers)
        {
            using var t = WithMapping();
            var log = new ListLog();
            var report = await UploadService.RunAsync(Request(t, Fake.Token, transport: TransportKind.Http), Services(handler: make()), log, CancellationToken.None);
            Assert.DoesNotContain(Fake.Token, log.All, StringComparison.Ordinal);
            Assert.All(report.Outcomes, o => Assert.DoesNotContain(Fake.Token, o.Summary, StringComparison.Ordinal));
            Assert.DoesNotContain(Fake.Token, report.RunNote ?? "", StringComparison.Ordinal);
        }

        // CLI transport, dry run, skip, refusal
        using var t2 = WithMapping();
        foreach (var req in new[] { Request(t2, Fake.Token), Request(t2, Fake.Token, dry: true), Request(t2, Fake.Token, endpoint: "https://upload.example.invalid/v2"), Request(t2, Fake.Token, types: new()) })
        {
            var log = new ListLog();
            await UploadService.RunAsync(req, Services(), log, CancellationToken.None);
            Assert.DoesNotContain(Fake.Token, log.All, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void The_redacting_log_is_the_last_line_of_defence()
    {
        var inner = new ListLog();
        var log = new RedactingLog(inner, new Secret(Fake.Token));
        log.Info("oops " + Fake.Token);
        log.Warn(Fake.Token);
        log.Error("x" + Fake.Token + "y");
        Assert.DoesNotContain(Fake.Token, inner.All, StringComparison.Ordinal);
        Assert.Contains("[redacted]", inner.All, StringComparison.Ordinal);
    }
}

public class CliEntryPointTests
{
    private static (ToolExit Exit, string Out, string Err) Run(DictionaryEnvironment env, UploadServices? services, params string[] args)
    {
        var o = new StringWriter();
        var e = new StringWriter();
        var exit = SymbolTool.RunCore(args, o, e, env, services ?? new UploadServices { ProcessRunner = new GuardedProcessRunner(new FakeRunner(), true), Delayer = new NoDelay() });
        return (exit, o.ToString(), e.ToString());
    }

    [Theory]
    [InlineData("--token")]
    [InlineData("--app-token=abc")]
    public void A_token_on_the_command_line_is_refused_and_not_echoed(string option)
    {
        var (exit, o, e) = Run(new DictionaryEnvironment(), null, "upload", "--root", "x", option, "SECRETVALUE-123");
        Assert.Equal(ToolExit.Usage, exit);
        Assert.DoesNotContain("SECRETVALUE", o + e, StringComparison.Ordinal);
        Assert.Contains("BUGSEE_APP_TOKEN", e, StringComparison.Ordinal); // the explanation, not the generic unknown-option text
    }

    [Fact]
    public void An_option_missing_its_value_does_not_swallow_the_next_option()
    {
        // "--http-token-scheme --dry-run": taking "--dry-run" as the scheme would turn a plan into a real upload.
        using var t = new TempDir();
        t.WriteText("mapping.txt", Builders.Mapping("mv1"));
        var runner = new FakeRunner();
        var env = new DictionaryEnvironment().Set("BUGSEE_APP_TOKEN", Fake.Token).Set("BUGSEE_ENDPOINT", Fake.Endpoint).Set("BUGSEE_TOOL_DEAD_ENDPOINT_ONLY", "1");
        var services = new UploadServices { ProcessRunner = new GuardedProcessRunner(runner, true), Delayer = new NoDelay() };

        var (exit, _, e) = Run(env, services, "upload", "--root", t.Path, "--kind", "mapping", "--type", "mapping=tp",
            "--cli-token-env", "CLI_TOKEN", "--cli-endpoint-env", "CLI_ENDPOINT", "--http-token-scheme", "--dry-run");

        Assert.Empty(runner.Specs); // nothing was spawned
        Assert.Equal(ToolExit.Usage, exit);
        Assert.Contains("--http-token-scheme needs a value", e, StringComparison.Ordinal);
    }

    [Fact]
    public void A_log_file_that_is_the_command_input_is_refused_before_it_is_opened()
    {
        using var t = new TempDir();
        var project = t.WriteText("App.csproj", "<Project>\n</Project>\n");
        var original = File.ReadAllBytes(project);
        File.CreateSymbolicLink(t.Combine("alias.log"), project);

        foreach (var log in new[] { project, t.Combine("alias.log") })
        {
            var (exit, _, e) = Run(new DictionaryEnvironment(), null, "edit", "--file", project, "--dry-run", "--log-file", log);

            Assert.Equal(original, File.ReadAllBytes(project)); // a dry run never destroys the project it was asked about
            Assert.Equal(ToolExit.Usage, exit);
            Assert.Contains("log file", e, StringComparison.Ordinal);
        }

        var map = t.WriteText("mapping.txt", Builders.Mapping("in"));
        var mapBytes = File.ReadAllBytes(map);
        var (upExit, _, _) = Run(new DictionaryEnvironment(), null, "upload", "--file", map, "--dry-run", "--log-file", map);
        Assert.Equal(mapBytes, File.ReadAllBytes(map));
        Assert.Equal(ToolExit.Usage, upExit);
    }

    [Fact]
    public void An_invalid_input_path_with_a_log_file_is_refused_not_thrown()
    {
        // The alias check resolves every input before the log is opened; an empty path must not escape as an exception.
        using var t = new TempDir();
        var log = t.Combine("run.log");

        var (exit, _, _) = Run(new DictionaryEnvironment(), null, "edit", "--file", "", "--dry-run", "--log-file", log);

        Assert.Equal(ToolExit.Refused, exit);
    }

    [Fact]
    public void An_inline_value_may_still_start_with_two_dashes()
    {
        var (args, problem) = Bugsee.Build.Cli.ToolArguments.Parse(new[] { "upload", "--root", "r", "--http-token-scheme=--odd", "--dry-run" });
        Assert.Null(problem);
        Assert.Equal("--odd", args!.HttpTokenScheme);
        Assert.True(args.DryRun);
    }

    [Fact]
    public void With_a_log_file_everything_goes_to_the_file_and_the_console_stays_empty_and_the_token_is_not_in_either()
    {
        using var t = new TempDir();
        t.WriteText("mapping.txt", Builders.Mapping("lf1"));
        var log = t.Combine("run.log");
        var env = new DictionaryEnvironment().Set("BUGSEE_APP_TOKEN", Fake.Token).Set("BUGSEE_ENDPOINT", Fake.Endpoint).Set("BUGSEE_TOOL_DEAD_ENDPOINT_ONLY", "1");
        var (exit, o, e) = Run(env, null, "upload", "--root", t.Path, "--dry-run", "--kind", "mapping", "--type", "mapping=tp", "--log-file", log);
        Assert.Equal(ToolExit.Ok, exit);
        Assert.Equal(string.Empty, o + e);
        var text = File.ReadAllText(log);
        Assert.Contains("Dry run", text, StringComparison.Ordinal);
        Assert.DoesNotContain(Fake.Token, text, StringComparison.Ordinal);
    }

    [Fact]
    public void A_log_file_held_by_a_running_upload_does_not_drop_the_second_upload()
    {
        using var t = new TempDir();
        t.WriteText("mapping.txt", Builders.Mapping("lf2"));
        var log = t.Combine("run.log");
        var env = new DictionaryEnvironment().Set("BUGSEE_APP_TOKEN", Fake.Token).Set("BUGSEE_ENDPOINT", Fake.Endpoint).Set("BUGSEE_TOOL_DEAD_ENDPOINT_ONLY", "1");
        using (new FileStream(log, FileMode.Create, FileAccess.Write, FileShare.None)) // the first, still running, upload (None: Unix does not enforce Read; Windows denies both)
        {
            var (exit, o, e) = Run(env, null, "upload", "--root", t.Path, "--dry-run", "--kind", "mapping", "--type", "mapping=tp", "--log-file", log);
            Assert.Equal(ToolExit.Ok, exit);
            Assert.Equal(string.Empty, o + e);
        }
        var siblings = Directory.GetFiles(t.Path, "run.*.log");
        Assert.Single(siblings);
        Assert.Contains("Dry run", File.ReadAllText(siblings[0]), StringComparison.Ordinal);
    }

    [Fact]
    public void Two_overlapping_opens_of_one_log_never_share_the_file()
    {
        using var t = new TempDir();
        var log = t.Combine("run.log");
        using var first = SymbolTool.OpenLog(log);
        Assert.NotNull(first);
        first!.WriteLine("first-run-line");
        using var second = SymbolTool.OpenLog(log); // the same call production makes, no hand-rolled FileStream
        Assert.NotNull(second);
        second!.WriteLine("second-run-line");
        first.Dispose();
        second.Dispose();
        Assert.Equal(2, Directory.GetFiles(t.Path, "run*.log").Length);
        Assert.Equal("first-run-line", File.ReadAllText(log, System.Text.Encoding.UTF8).Trim()); // not truncated or interleaved
    }

    [Fact]
    public void A_log_in_a_directory_that_does_not_exist_yet_is_created_not_dropped()
    {
        using var t = new TempDir();
        var log = t.Combine("logs/bugsee/upload.log");
        using var w = SymbolTool.OpenLog(log);
        Assert.NotNull(w);
        w!.WriteLine("line");
        w.Dispose();
        Assert.True(File.Exists(log));
    }

    [Fact]
    public void A_log_whose_directory_cannot_be_created_falls_back_to_the_temp_directory()
    {
        using var t = new TempDir();
        File.WriteAllText(t.Combine("blocker"), "x"); // a file where the directory would have to be
        var log = t.Combine("blocker/sub/upload.log");
        using var w = SymbolTool.OpenLog(log);
        Assert.NotNull(w);
        var fs = (FileStream)w!.BaseStream;
        var fallback = fs.Name;
        w.WriteLine("line");
        w.Dispose();
        try
        {
            Assert.StartsWith(Path.GetFullPath(Path.GetTempPath()), Path.GetFullPath(fallback), StringComparison.Ordinal);
            Assert.False(File.Exists(log));
        }
        finally { File.Delete(fallback); }
    }

    [Fact]
    public void The_temp_fallback_log_never_follows_a_symlink_planted_at_the_predictable_name()
    {
        using var t = new TempDir();
        File.WriteAllText(t.Combine("blocker"), "x");
        var name = "upload-" + Guid.NewGuid().ToString("N") + ".log";
        var victim = t.Combine("victim.txt");
        File.WriteAllText(victim, "precious");
        var planted = Path.Combine(Path.GetTempPath(), name);
        try { File.CreateSymbolicLink(planted, victim); }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is PlatformNotSupportedException) { return; }
        try
        {
            using var w = SymbolTool.OpenLog(t.Combine("blocker/sub/" + name));
            Assert.NotNull(w); // the upload still gets a log
            w!.WriteLine("line");
            w.Dispose();
            Assert.Equal("precious", File.ReadAllText(victim));
        }
        finally { File.Delete(planted); }
    }

    [Fact]
    public void Usage_errors_exit_1()
    {
        Assert.Equal(ToolExit.Usage, Run(new DictionaryEnvironment(), null).Exit);
        Assert.Equal(ToolExit.Usage, Run(new DictionaryEnvironment(), null, "frobnicate").Exit);
        Assert.Equal(ToolExit.Usage, Run(new DictionaryEnvironment(), null, "upload", "--bogus").Exit);
        Assert.Equal(ToolExit.Usage, Run(new DictionaryEnvironment(), null, "upload").Exit);
        Assert.Equal(ToolExit.Usage, Run(new DictionaryEnvironment(), null, "upload", "--root", "x", "--kind", "nope").Exit);
        Assert.Equal(ToolExit.Usage, Run(new DictionaryEnvironment(), null, "upload", "--root", "x", "--type", "pdb=--evil").Exit);
        Assert.Equal(ToolExit.Usage, Run(new DictionaryEnvironment(), null, "edit").Exit);
        Assert.Equal(ToolExit.Ok, Run(new DictionaryEnvironment(), null, "--help").Exit);
    }

    [Fact]
    public void Discover_prints_found_and_skipped_files_and_exits_3_when_empty()
    {
        using var t = new TempDir();
        t.WriteText("mapping.txt", Builders.Mapping("zz"));
        var (exit, o, _) = Run(new DictionaryEnvironment(), null, "discover", "--root", t.Path, "--kind", "mapping");
        Assert.Equal(ToolExit.Ok, exit);
        Assert.Contains("mapping.txt\t", o, StringComparison.Ordinal);
        Assert.Contains("zz", o, StringComparison.Ordinal);

        using var empty = new TempDir();
        Assert.Equal(ToolExit.NothingFound, Run(new DictionaryEnvironment(), null, "discover", "--root", empty.Path).Exit);
    }

    [Fact]
    public void Upload_end_to_end_through_the_cli_with_a_fake_runner()
    {
        using var t = new TempDir();
        t.WriteText("mapping.txt", Builders.Mapping("e2e"));
        var runner = new FakeRunner();
        var env = new DictionaryEnvironment().Set("BUGSEE_APP_TOKEN", Fake.Token).Set("BUGSEE_ENDPOINT", Fake.Endpoint);
        var services = new UploadServices { ProcessRunner = runner, Delayer = new NoDelay() };

        var (exit, o, e) = Run(env, services, "upload", "--root", t.Path, "--kind", "mapping", "--type", "mapping=tp",
            "--cli-token-env", "FAKE_TOKEN_VAR", "--cli-endpoint-env", "FAKE_ENDPOINT_VAR");

        Assert.Equal(ToolExit.Ok, exit);
        Assert.Single(runner.Specs);
        Assert.DoesNotContain(Fake.Token, o + e, StringComparison.Ordinal);
    }

    [Fact]
    public void The_dead_endpoint_guard_variable_blocks_a_live_endpoint_and_a_missing_one()
    {
        using var t = new TempDir();
        t.WriteText("mapping.txt", Builders.Mapping("g"));
        var runner = new FakeRunner();
        var services = new UploadServices { ProcessRunner = runner, Delayer = new NoDelay() };
        foreach (var endpoint in new[] { "https://api.example.com", null })
        {
            var env = new DictionaryEnvironment().Set("BUGSEE_APP_TOKEN", Fake.Token).Set("BUGSEE_TOOL_DEAD_ENDPOINT_ONLY", "1");
            if (endpoint != null) env.Set("BUGSEE_ENDPOINT", endpoint);
            var (exit, _, _) = Run(env, services, "upload", "--root", t.Path, "--kind", "mapping", "--type", "mapping=tp",
                "--cli-token-env", "A", "--cli-endpoint-env", "B");
            Assert.Equal(ToolExit.Refused, exit);
        }
        Assert.Empty(runner.Specs);
    }

    [Fact]
    public void An_unexpected_exception_exits_with_the_class_name_only()
    {
        using var t = new TempDir();
        t.WriteText("mapping.txt", Builders.Mapping("boom"));
        var env = new DictionaryEnvironment().Set("BUGSEE_APP_TOKEN", Fake.Token).Set("BUGSEE_ENDPOINT", Fake.Endpoint);
        var services = new UploadServices
        {
            ProcessRunner = new ThrowingRunner(),
            Delayer = new NoDelay(),
        };
        var (exit, o, e) = Run(env, services, "upload", "--root", t.Path, "--kind", "mapping", "--type", "mapping=tp",
            "--cli-token-env", "A", "--cli-endpoint-env", "B");
        Assert.Equal(ToolExit.Refused, exit);
        Assert.DoesNotContain(Fake.Token, o + e, StringComparison.Ordinal);
        Assert.Contains("InvalidOperationException", e, StringComparison.Ordinal);
    }

    private sealed class ThrowingRunner : IProcessRunner
    {
        public Task<ProcessRunResult> RunAsync(ProcessSpec spec, CancellationToken ct) =>
            throw new InvalidOperationException("boom with " + Fake.Token + " and " + spec.Environment.Values.FirstOrDefault());
    }
}

public class GuardedDetachedLauncherTests
{
    [Fact]
    public void A_live_endpoint_is_never_launched_and_a_dead_one_delegates()
    {
        var inner = new FakeLauncher();
        var guarded = new GuardedDetachedLauncher(inner, true);
        Assert.False(guarded.Start(new ProcessSpec("x", new List<string>(), new Dictionary<string, string>(), "https://api.example.com")));
        Assert.Empty(inner.Started);
        Assert.True(guarded.Start(new ProcessSpec("x", new List<string>(), new Dictionary<string, string>(), "https://upload.example.invalid")));
        Assert.Single(inner.Started);
    }
}
