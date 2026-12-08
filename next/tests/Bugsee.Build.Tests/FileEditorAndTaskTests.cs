using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Bugsee.Build.Edit;
using Bugsee.Build.Safety;
using Bugsee.Build.Tasks;
using Bugsee.Build.Upload;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using Xunit;

namespace Bugsee.Build.Tests;

public class ProjectFileEditorTests
{
    private const string Project = "<Project Sdk=\"Microsoft.NET.Sdk\">\r\n  <PropertyGroup>\r\n    <TargetFramework>net8.0</TargetFramework>\r\n  </PropertyGroup>\r\n</Project>\r\n";
    private static readonly SymbolsOptions On = new(true, null);

    private static string Write(TempDir t, string name, byte[] bytes) => t.WriteFile(name, bytes);
    private static byte[] Utf8(string s, bool bom = false) => (bom ? new byte[] { 0xEF, 0xBB, 0xBF } : Array.Empty<byte>()).Concat(Encoding.UTF8.GetBytes(s)).ToArray();

    [Fact]
    public void Apply_then_remove_restores_the_exact_bytes_including_a_bom_and_crlf()
    {
        using var t = new TempDir();
        var original = Utf8(Project, bom: true);
        var path = Write(t, "App.csproj", original);

        var applied = ProjectFileEditor.Run(path, EditAction.Apply, On, false, default);
        Assert.Equal(EditStatus.Applied, applied.Status);
        Assert.True(applied.Written);
        var edited = File.ReadAllBytes(path);
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, edited.Take(3).ToArray());
        Assert.Contains("\r\n  <!-- bugsee:begin symbols v1 -->\r\n", Encoding.UTF8.GetString(edited), StringComparison.Ordinal);

        Assert.False(ProjectFileEditor.Run(path, EditAction.Apply, On, false, default).Written); // idempotent: no write at all
        Assert.Equal(edited, File.ReadAllBytes(path));

        var removed = ProjectFileEditor.Run(path, EditAction.Remove, null, false, default);
        Assert.Equal(EditStatus.Removed, removed.Status);
        Assert.Equal(original, File.ReadAllBytes(path));
    }

    [Fact]
    public void Dry_run_reports_the_lines_and_writes_nothing()
    {
        using var t = new TempDir();
        var path = Write(t, "App.csproj", Utf8(Project));
        var before = File.GetLastWriteTimeUtc(path);

        var outcome = ProjectFileEditor.Run(path, EditAction.Apply, On, true, default);

        Assert.False(outcome.Written);
        Assert.Equal(EditStatus.Applied, outcome.Status);
        Assert.Contains(outcome.AddedLines, l => l.Contains("BugseeUploadSymbols", StringComparison.Ordinal));
        Assert.Equal(Utf8(Project), File.ReadAllBytes(path));
        Assert.Equal(before, File.GetLastWriteTimeUtc(path));
        Assert.Single(Directory.GetFileSystemEntries(t.Path)); // no temp file left behind
    }

    [Fact]
    public void Removing_stray_markers_around_customer_lines_reports_only_the_marker_lines()
    {
        // Two stray begin markers surround the customer's own group. Remove deletes the two marker lines only; the
        // report must not claim the customer's lines were removed and re-added (it would print their values), and a
        // surviving value that equals the credential must not make the marker-only removal look like a token write.
        using var t = new TempDir();
        const string privateValue = "tok-customer-private-777";
        var text = "<Project>\n  <!-- bugsee:begin symbols v1 -->\n  <PropertyGroup>\n    <Signing>" + privateValue + "</Signing>\n  </PropertyGroup>\n  <!-- bugsee:begin symbols v1 -->\n</Project>\n";
        var path = Write(t, "App.csproj", Utf8(text));

        var outcome = ProjectFileEditor.Run(path, EditAction.Remove, null, true, default);

        Assert.Equal(EditStatus.Removed, outcome.Status);
        Assert.Empty(outcome.AddedLines);
        Assert.Equal(new[] { "  <!-- bugsee:begin symbols v1 -->", "  <!-- bugsee:begin symbols v1 -->" }, outcome.RemovedLines);

        var guarded = ProjectFileEditor.Run(path, EditAction.Remove, null, true, new Secret(privateValue));
        Assert.Equal(EditStatus.Removed, guarded.Status);
    }

    [Fact]
    public void Removing_a_stray_marker_that_joins_a_cr_and_an_lf_does_not_report_the_customer_line()
    {
        // The customer line ends in a lone CR and the marker line in LF: once the marker is gone the two terminators
        // meet. The customer's text is unchanged, so it must not be reported (or guarded) as removed and re-added.
        using var t = new TempDir();
        const string privateValue = "tok-customer-private-888";
        var text = "<Project>\n  <PropertyGroup><Signing>" + privateValue + "</Signing></PropertyGroup>\r  <!-- bugsee:end symbols -->\n\n</Project>\n";
        var path = Write(t, "App.csproj", Utf8(text));

        var outcome = ProjectFileEditor.Run(path, EditAction.Remove, null, true, default);

        Assert.Equal(EditStatus.Removed, outcome.Status);
        Assert.DoesNotContain(outcome.AddedLines.Concat(outcome.RemovedLines), l => l.Contains(privateValue, StringComparison.Ordinal));

        var guarded = ProjectFileEditor.Run(path, EditAction.Remove, null, true, new Secret(privateValue));
        Assert.Equal(EditStatus.Removed, guarded.Status);
    }

    [Fact]
    public void A_change_made_while_editing_is_never_clobbered()
    {
        using var t = new TempDir();
        var path = Write(t, "App.csproj", Utf8(Project));
        var theirs = Project.Replace("net8.0", "net9.0");

        var outcome = ProjectFileEditor.Run(path, EditAction.Apply, On, false, default,
            beforeSwap: () => File.WriteAllBytes(path, Utf8(theirs)));

        Assert.Equal(EditStatus.Refused, outcome.Status);
        Assert.False(outcome.Written);
        Assert.Equal(Utf8(theirs), File.ReadAllBytes(path));
        Assert.Single(Directory.GetFileSystemEntries(t.Path));
    }

    [Fact]
    public void The_staged_copy_of_a_private_project_is_never_readable_by_others()
    {
        // The whole new project is written to the temp file before the swap; a 0600 project must not be staged as
        // 0644 (umask 022) for that interval. The final file keeps the original mode.
        if (OperatingSystem.IsWindows()) return;
        using var t = new TempDir();
        var path = Write(t, "App.csproj", Utf8(Project));
        var owner = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        File.SetUnixFileMode(path, owner);
        UnixFileMode? staged = null;

        var outcome = ProjectFileEditor.Run(path, EditAction.Apply, On, false, default, afterStage: temp => staged = OperatingSystem.IsWindows() ? null : File.GetUnixFileMode(temp));

        Assert.Equal(EditStatus.Applied, outcome.Status);
        Assert.NotNull(staged);
        Assert.Equal(UnixFileMode.None, staged!.Value & ~owner);
        Assert.Equal(owner, File.GetUnixFileMode(path));
    }

    [Fact]
    public void The_file_mode_is_kept()
    {
        if (OperatingSystem.IsWindows()) return;
        using var t = new TempDir();
        var path = Write(t, "App.csproj", Utf8(Project));
        File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.OtherRead | UnixFileMode.UserExecute);
        var mode = File.GetUnixFileMode(path);
        Assert.Equal(EditStatus.Applied, ProjectFileEditor.Run(path, EditAction.Apply, On, false, default).Status);
        Assert.Equal(mode, File.GetUnixFileMode(path));
    }

    [Fact]
    public void Files_it_must_not_touch_are_refused_untouched_with_a_message_that_names_the_file()
    {
        using var t = new TempDir();
        var cases = new List<(string Path, string Why)>();

        var txt = Write(t, "notes.txt", Utf8(Project));
        cases.Add((txt, "wrong extension"));

        var utf16 = Write(t, "u16.csproj", new byte[] { 0xFF, 0xFE, 0x3C, 0x00 });
        cases.Add((utf16, "utf-16"));

        var bad = Write(t, "bad.csproj", new byte[] { 0x3C, 0xC3, 0x28, 0x3E });
        cases.Add((bad, "invalid utf-8"));

        var nul = Write(t, "nul.csproj", Utf8("<Project>\0</Project>\n"));
        cases.Add((nul, "nul"));

        var ro = Write(t, "ro.csproj", Utf8(Project));
        File.SetAttributes(ro, FileAttributes.ReadOnly);
        cases.Add((ro, "read-only"));

        var real = Write(t, "real.csproj", Utf8(Project));
        var link = t.Combine("link.csproj");
        File.CreateSymbolicLink(link, real);
        cases.Add((link, "symlink"));

        cases.Add((t.Combine("missing.csproj"), "missing"));

        foreach (var (path, why) in cases)
        {
            var before = File.Exists(path) ? File.ReadAllBytes(path) : null;
            var outcome = ProjectFileEditor.Run(path, EditAction.Apply, On, false, default);
            Assert.True(outcome.Status == EditStatus.Refused, why);
            Assert.Contains(Path.GetFileName(path), outcome.Note, StringComparison.Ordinal);
            Assert.Equal(before, File.Exists(path) ? File.ReadAllBytes(path) : null);
        }
        Assert.False(File.Exists(t.Combine("missing.csproj")));
        File.SetAttributes(ro, FileAttributes.Normal);
    }

    [Fact]
    public void A_refusal_never_echoes_file_content()
    {
        using var t = new TempDir();
        var path = Write(t, "App.csproj", Utf8("<Project>\n<A>SENTINEL_VALUE_7731<A>\n</Project>\n"));
        var outcome = ProjectFileEditor.Run(path, EditAction.Apply, On, false, default);
        Assert.Equal(EditStatus.Refused, outcome.Status);
        Assert.DoesNotContain("SENTINEL_VALUE_7731", outcome.Note, StringComparison.Ordinal);
    }

    [Fact]
    public void A_token_can_never_be_written_into_the_file()
    {
        // The recipe has no free-text field. As a second line of defence, an edit whose ADDED lines contain the held credential
        // is refused: provable here by using a credential that equals a value the recipe does write.
        using var t = new TempDir();
        var path = Write(t, "App.csproj", Utf8(Project));
        var outcome = ProjectFileEditor.Run(path, EditAction.Apply, On, false, new Secret("true"));
        Assert.Equal(EditStatus.Refused, outcome.Status);
        Assert.Equal(Utf8(Project), File.ReadAllBytes(path));

        // A credential that merely appears elsewhere in the customer's own file is not our business.
        var other = Write(t, "Other.csproj", Utf8(Project.Replace("net8.0", "tok-xyz-123")));
        Assert.Equal(EditStatus.Applied, ProjectFileEditor.Run(other, EditAction.Apply, On, false, new Secret("tok-xyz-123")).Status);
    }

    [Fact]
    public void The_recipe_has_no_free_text_field_that_could_carry_a_token()
    {
        var fields = typeof(SymbolsOptions).GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.Name != "EqualityContract").Select(p => p.Name).OrderBy(n => n).ToArray();
        Assert.Equal(new[] { "Kinds", "UploadSymbols" }, fields);
        Assert.NotNull(new SymbolsOptions(true, "tok-LEAKCANARY").Validate());
    }
}

internal sealed class FakeEngine : IBuildEngine
{
    public List<string> Messages { get; } = new();
    public List<(MessageImportance Importance, string Text)> ImportedMessages { get; } = new();
    public List<string> Warnings { get; } = new();
    public List<string> Errors { get; } = new();
    public string All => string.Join("\n", Messages.Concat(Warnings).Concat(Errors));
    public bool ContinueOnError => false;
    public int LineNumberOfTaskNode => 0;
    public int ColumnNumberOfTaskNode => 0;
    public string ProjectFileOfTaskNode => "fake.proj";
    public void LogCustomEvent(CustomBuildEventArgs e) { }
    public void LogErrorEvent(BuildErrorEventArgs e) => Errors.Add(e.Code + ": " + e.Message);
    public void LogMessageEvent(BuildMessageEventArgs e)
    {
        Messages.Add(e.Message ?? "");
        ImportedMessages.Add((e.Importance, e.Message ?? ""));
    }
    public void LogWarningEvent(BuildWarningEventArgs e) => Warnings.Add(e.Code + ": " + e.Message);
    public bool BuildProjectFile(string projectFileName, string[] targetNames, IDictionary globalProperties, IDictionary targetOutputs) => true;
}

public class MsBuildTaskTests
{
    private static ITaskItem[] Items(params string[] paths) => paths.Select(p => (ITaskItem)new TaskItem(p)).ToArray();

    [Fact]
    public void FindSymbols_returns_items_with_kind_debug_id_and_size()
    {
        using var t = new TempDir();
        t.WriteText("out/mapping.txt", Builders.Mapping("mid"));
        var engine = new FakeEngine();
        var task = new BugseeFindSymbols { BuildEngine = engine, Roots = Items(t.Path), Kinds = "mapping" };

        Assert.True(task.Execute());

        var item = Assert.Single(task.Symbols);
        Assert.Equal("AndroidMapping", item.GetMetadata("Kind"));
        Assert.Equal("mid", item.GetMetadata("DebugId"));
        Assert.True(long.Parse(item.GetMetadata("Size")) > 0);
    }

    [Fact]
    public void FindSymbols_rejects_an_unknown_kind_with_an_error()
    {
        var engine = new FakeEngine();
        Assert.False(new BugseeFindSymbols { BuildEngine = engine, Roots = Items("x"), Kinds = "pdb;bogus" }.Execute());
        Assert.Single(engine.Errors);
    }

    private static BugseeUploadSymbols Upload(FakeEngine engine, TempDir t, DictionaryEnvironment env, FakeRunner runner, bool failOnError = false, bool dry = false) => new()
    {
        BuildEngine = engine,
        Roots = Items(t.Path),
        Kinds = "mapping",
        UploadTypes = new ITaskItem[] { new TaskItem("mapping", new Dictionary<string, string> { ["Type"] = "tp" }) },
        CliTokenEnvironmentVariable = "FAKE_TOKEN_VAR",
        CliEndpointEnvironmentVariable = "FAKE_ENDPOINT_VAR",
        Wait = true,
        FailOnError = failOnError,
        DryRun = dry,
        EnvironmentOverride = env,
        ServicesOverride = new UploadServices { ProcessRunner = runner, Delayer = new NoDelay() },
    };

    private sealed class BlockingRunner : IProcessRunner
    {
        public System.Threading.ManualResetEventSlim Started { get; } = new();
        public async System.Threading.Tasks.Task<ProcessRunResult> RunAsync(ProcessSpec spec, System.Threading.CancellationToken ct)
        {
            Started.Set();
            await System.Threading.Tasks.Task.Delay(System.Threading.Timeout.Infinite, ct);
            return new ProcessRunResult(true, 0);
        }
    }

    [Fact]
    public void Cancelling_the_task_stops_a_waiting_upload_promptly()
    {
        using var t = new TempDir();
        t.WriteText("mapping.txt", Builders.Mapping("c1"));
        var runner = new BlockingRunner();
        var task = new BugseeUploadSymbols
        {
            BuildEngine = new FakeEngine(), Roots = Items(t.Path), Kinds = "mapping", Wait = true, TimeoutSeconds = 120,
            UploadTypes = new ITaskItem[] { new TaskItem("mapping", new Dictionary<string, string> { ["Type"] = "tp" }) },
            CliTokenEnvironmentVariable = "FAKE_TOKEN_VAR", CliEndpointEnvironmentVariable = "FAKE_ENDPOINT_VAR",
            EnvironmentOverride = GoodEnv(),
            ServicesOverride = new UploadServices { ProcessRunner = runner, Delayer = new NoDelay() },
        };
        var run = System.Threading.Tasks.Task.Run(task.Execute);
        Assert.True(runner.Started.Wait(TimeSpan.FromSeconds(20)));

        ((ICancelableTask)task).Cancel();

        Assert.True(System.Threading.SpinWait.SpinUntil(() => run.IsCompleted, TimeSpan.FromSeconds(10)), "Execute stayed blocked after Cancel()");
    }

    [Fact]
    public void The_default_detached_log_is_not_a_predictable_shared_temp_name_and_never_follows_a_symlink()
    {
        using var t = new TempDir();
        t.WriteText("mapping.txt", Builders.Mapping("s1"));
        var victim = t.Combine("victim.txt");
        File.WriteAllText(victim, "precious");
        var predictable = Path.Combine(Path.GetTempPath(), "bugsee-symbols-upload.log");
        if (File.Exists(predictable) || Directory.Exists(predictable) || new FileInfo(predictable).LinkTarget != null)
        {
            return; // somebody else's file at the old name: not ours to touch
        }
        try { File.CreateSymbolicLink(predictable, victim); }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is PlatformNotSupportedException) { return; }
        try
        {
            var launcher = new FakeLauncher();
            var task = Detached(new FakeEngine(), t, GoodEnv(), launcher, new FakeRunner());
            task.LogFile = string.Empty;
            Assert.True(task.Execute());

            var spec = Assert.Single(launcher.Started);
            var logArg = spec.Arguments[spec.Arguments.ToList().IndexOf("--log-file") + 1];
            Assert.NotEqual(predictable, logArg);
            Assert.Equal("precious", File.ReadAllText(victim));
        }
        finally { File.Delete(predictable); }
    }

    private static DictionaryEnvironment GoodEnv() =>
        new DictionaryEnvironment().Set("BUGSEE_APP_TOKEN", Fake.Token).Set("BUGSEE_ENDPOINT", Fake.Endpoint).Set("BUGSEE_TOOL_DEAD_ENDPOINT_ONLY", "1");

    [Fact]
    public void UploadSymbols_uploads_and_never_logs_the_token()
    {
        using var t = new TempDir();
        t.WriteText("mapping.txt", Builders.Mapping("u1"));
        var engine = new FakeEngine();
        var runner = new FakeRunner();

        Assert.True(Upload(engine, t, GoodEnv(), runner).Execute());

        Assert.Single(runner.Specs);
        Assert.DoesNotContain(Fake.Token, engine.All, StringComparison.Ordinal);
        Assert.Empty(engine.Errors);
    }

    [Fact]
    public void FailOnError_with_a_failed_upload_logs_an_error_with_the_outcome_before_returning_false()
    {
        using var t = new TempDir();
        t.WriteText("mapping.txt", Builders.Mapping("f1"));
        var engine = new FakeEngine();
        var runner = new FakeRunner { Result = _ => new ProcessRunResult(true, 3) };

        Assert.False(Upload(engine, t, GoodEnv(), runner, failOnError: true).Execute());

        var error = Assert.Single(engine.Errors);
        Assert.Contains("BSYME", error, StringComparison.Ordinal);
        Assert.Contains("failed", error, StringComparison.Ordinal);
        Assert.DoesNotContain(Fake.Token, engine.All, StringComparison.Ordinal);
    }

    [Fact]
    public void Without_FailOnError_a_failed_upload_returns_true_and_logs_no_error()
    {
        using var t = new TempDir();
        t.WriteText("mapping.txt", Builders.Mapping("f2"));
        var engine = new FakeEngine();
        var runner = new FakeRunner { Result = _ => new ProcessRunResult(true, 3) };

        Assert.True(Upload(engine, t, GoodEnv(), runner).Execute());
        Assert.Empty(engine.Errors);
    }

    [Fact]
    public void An_ordinary_skip_is_a_low_importance_message_not_a_high_one()
    {
        // The default root is $(OutDir): every dependency without a symbol file is an ordinary skip, and at High
        // importance each one would print a line into the normal build output of every Release build.
        using var t = new TempDir();
        t.WriteText("out/mapping.txt", Builders.Mapping("s1"));
        t.WriteText("other/mapping.txt", "this is not a mapping file at all\n");
        var engine = new FakeEngine();
        var runner = new FakeRunner();

        Assert.True(Upload(engine, t, GoodEnv(), runner).Execute());

        var skip = Assert.Single(engine.ImportedMessages, m => m.Text.Contains("Skipped AndroidMapping", StringComparison.Ordinal));
        Assert.Equal(MessageImportance.Low, skip.Importance);
        Assert.Empty(engine.Warnings);
    }

    [Fact]
    public void A_missing_token_is_a_quiet_skip_that_does_not_fail_or_warn()
    {
        using var t = new TempDir();
        t.WriteText("mapping.txt", Builders.Mapping("u2"));
        var engine = new FakeEngine();
        var runner = new FakeRunner();
        var env = new DictionaryEnvironment().Set("BUGSEE_ENDPOINT", Fake.Endpoint);

        Assert.True(Upload(engine, t, env, runner, failOnError: true).Execute());

        Assert.Empty(runner.Specs);
        Assert.Empty(engine.Warnings);
        Assert.Contains("skipped", engine.All, StringComparison.Ordinal);
    }

    private static BugseeUploadSymbols Detached(FakeEngine engine, TempDir t, DictionaryEnvironment env, FakeLauncher launcher, FakeRunner runner) => new()
    {
        BuildEngine = engine,
        Roots = Items(t.Path),
        Kinds = "mapping",
        UploadTypes = new ITaskItem[] { new TaskItem("mapping", new Dictionary<string, string> { ["Type"] = "tp" }) },
        CliTokenEnvironmentVariable = "FAKE_TOKEN_VAR",
        CliEndpointEnvironmentVariable = "FAKE_ENDPOINT_VAR",
        LogFile = t.Combine("upload.log"),
        EnvironmentOverride = env,
        ServicesOverride = new UploadServices { Launcher = launcher, ProcessRunner = runner, Delayer = new NoDelay() },
    };

    [Fact]
    public void By_default_the_upload_is_a_detached_launch_the_build_does_not_wait_for_and_nothing_runs_in_process()
    {
        using var t = new TempDir();
        t.WriteText("mapping.txt", Builders.Mapping("d1"));
        var engine = new FakeEngine();
        var launcher = new FakeLauncher();
        var runner = new FakeRunner();

        Assert.True(Detached(engine, t, GoodEnv(), launcher, runner).Execute());

        var spec = Assert.Single(launcher.Started);
        Assert.Empty(runner.Specs); // no synchronous upload
        Assert.Equal("upload", spec.Arguments[0]);
        Assert.Contains("--log-file", spec.Arguments);
        Assert.Contains("mapping=tp", spec.Arguments);
        // The credential is in the child's environment only: not on its command line, not in the build log.
        Assert.DoesNotContain(spec.Arguments, a => a.Contains(Fake.Token, StringComparison.Ordinal));
        Assert.Equal(Fake.Token, spec.Environment["BUGSEE_APP_TOKEN"]);
        Assert.DoesNotContain(Fake.Token, engine.All, StringComparison.Ordinal);
        Assert.Contains("in the background", engine.All, StringComparison.Ordinal);
        Assert.Empty(engine.Warnings);
    }

    /// <summary>The path the build log names must be the file the detached child really writes: the child opens what it is given.</summary>
    private static void AssertThePrintedLogIsTheOneTheChildWrites(FakeEngine engine, FakeLauncher launcher)
    {
        const string marker = "Its log: ";
        var line = Assert.Single(engine.Messages, m => m.Contains(marker, StringComparison.Ordinal));
        var printed = line.Substring(line.IndexOf(marker, StringComparison.Ordinal) + marker.Length);
        var spec = Assert.Single(launcher.Started);
        var given = spec.Arguments[spec.Arguments.ToList().IndexOf("--log-file") + 1];
        Assert.Equal(printed, given);
        string actual;
        using (var child = Bugsee.Build.SymbolTool.OpenLog(given)) // the same call the child makes
        {
            Assert.NotNull(child);
            actual = ((FileStream)child!.BaseStream).Name;
        }
        try { Assert.Equal(printed, actual); }
        finally
        {
            var dir = Path.GetDirectoryName(actual)!;
            if (Path.GetFileName(dir).StartsWith("bugsee-symbols-", StringComparison.Ordinal)) Directory.Delete(dir, recursive: true); // a private temp fallback
        }
    }

    [Fact]
    public void The_printed_detached_log_is_the_file_the_upload_writes_when_an_earlier_upload_still_holds_the_configured_one()
    {
        using var t = new TempDir();
        var engine = new FakeEngine();
        var launcher = new FakeLauncher();
        var task = Detached(engine, t, GoodEnv(), launcher, new FakeRunner());
        using var earlier = Bugsee.Build.SymbolTool.OpenLog(task.LogFile); // a previous build's upload is still running
        Assert.NotNull(earlier);

        Assert.True(task.Execute());

        AssertThePrintedLogIsTheOneTheChildWrites(engine, launcher);
    }

    [Fact]
    public void A_detached_log_that_is_a_symbol_input_is_refused_before_it_is_opened()
    {
        // Opening the log truncates it: the task's own probe must not empty the mapping file it was asked to upload.
        using var t = new TempDir();
        var map = t.WriteText("out/mapping.txt", Builders.Mapping("in"));
        var bytes = File.ReadAllBytes(map);
        var engine = new FakeEngine();
        var launcher = new FakeLauncher { Succeeds = false };
        var task = Detached(engine, t, GoodEnv(), launcher, new FakeRunner());
        task.Roots = Array.Empty<ITaskItem>();
        task.Files = Items(map);
        task.LogFile = map;

        Assert.True(task.Execute());

        Assert.Equal(bytes, File.ReadAllBytes(map));
        Assert.Empty(launcher.Started);
    }

    [Fact]
    public void The_printed_detached_log_is_the_file_the_upload_writes_when_the_configured_directory_cannot_be_created()
    {
        using var t = new TempDir();
        File.WriteAllText(t.Combine("blocker"), "x"); // a file where the directory would have to be
        var engine = new FakeEngine();
        var launcher = new FakeLauncher();
        var task = Detached(engine, t, GoodEnv(), launcher, new FakeRunner());
        task.LogFile = t.Combine("blocker/sub/upload.log");

        Assert.True(task.Execute());

        AssertThePrintedLogIsTheOneTheChildWrites(engine, launcher);
    }

    [Fact]
    public void A_detached_launch_with_no_token_starts_nothing_and_logs_one_skip_line()
    {
        using var t = new TempDir();
        var engine = new FakeEngine();
        var launcher = new FakeLauncher();

        Assert.True(Detached(engine, t, new DictionaryEnvironment(), launcher, new FakeRunner()).Execute());

        Assert.Empty(launcher.Started);
        Assert.Empty(engine.Warnings);
        Assert.Single(engine.Messages, m => m.Contains("skipped", StringComparison.Ordinal));
    }

    [Fact]
    public void A_detached_launch_that_cannot_start_the_tool_is_a_message_and_never_fails_the_build()
    {
        using var t = new TempDir();
        var engine = new FakeEngine();
        Assert.True(Detached(engine, t, GoodEnv(), new FakeLauncher { Succeeds = false }, new FakeRunner()).Execute());
        Assert.Empty(engine.Warnings); // a warning would fail -warnaserror builds
        Assert.Single(engine.Messages, m => m.Contains("was not started", StringComparison.Ordinal));
        Assert.DoesNotContain(Fake.Token, engine.All, StringComparison.Ordinal);
    }

    [Fact]
    public void A_detached_launch_with_an_unconfigured_cli_contract_starts_nothing_and_says_so_in_the_build_log()
    {
        using var t = new TempDir();
        var engine = new FakeEngine();
        var launcher = new FakeLauncher();
        var task = Detached(engine, t, GoodEnv(), launcher, new FakeRunner());
        task.CliTokenEnvironmentVariable = "";
        Assert.True(task.Execute());
        Assert.Empty(launcher.Started);
        Assert.Contains("BSYMR", engine.All, StringComparison.Ordinal);
        Assert.Empty(engine.Warnings); // a warning would fail -warnaserror builds
        Assert.Empty(engine.Errors);
    }

    /// <summary>
    /// The SAME configuration through both paths: default kinds (pdb;dsym;mapping), an upload type for only some kinds,
    /// and a root holding one mapping file. The waiting path runs in the task; the detached path is the launch the
    /// task makes plus the child (bugsee-symbols upload) run with exactly the arguments and environment it was given.
    /// </summary>
    private static (bool Uploaded, string Log, FakeEngine Engine) WaitingRun(TempDir t, ITaskItem[] types)
    {
        var engine = new FakeEngine();
        var runner = new FakeRunner();
        var task = new BugseeUploadSymbols
        {
            BuildEngine = engine, Roots = Items(t.Path), UploadTypes = types, Wait = true,
            CliTokenEnvironmentVariable = "FAKE_TOKEN_VAR", CliEndpointEnvironmentVariable = "FAKE_ENDPOINT_VAR",
            EnvironmentOverride = GoodEnv(),
            ServicesOverride = new UploadServices { ProcessRunner = runner, Delayer = new NoDelay() },
        };
        Assert.True(task.Execute());
        return (runner.Specs.Count == 1, engine.All, engine);
    }

    private static (bool Launched, bool Uploaded, string Log, FakeEngine Engine) DetachedRun(TempDir t, ITaskItem[] types)
    {
        var engine = new FakeEngine();
        var launcher = new FakeLauncher();
        var task = new BugseeUploadSymbols
        {
            BuildEngine = engine, Roots = Items(t.Path), UploadTypes = types,
            CliTokenEnvironmentVariable = "FAKE_TOKEN_VAR", CliEndpointEnvironmentVariable = "FAKE_ENDPOINT_VAR",
            LogFile = t.Combine("logs/detached-" + Guid.NewGuid().ToString("N") + ".log"),
            EnvironmentOverride = GoodEnv(),
            ServicesOverride = new UploadServices { Launcher = launcher, Delayer = new NoDelay() },
        };
        Assert.True(task.Execute());
        if (launcher.Started.Count == 0) return (false, false, engine.All, engine);

        var spec = Assert.Single(launcher.Started);
        var childEnv = new DictionaryEnvironment().Set("BUGSEE_TOOL_DEAD_ENDPOINT_ONLY", "1");
        foreach (var kv in spec.Environment) childEnv.Set(kv.Key, kv.Value);
        var runner = new FakeRunner();
        Bugsee.Build.SymbolTool.RunCore(spec.Arguments.ToArray(), TextWriter.Null, TextWriter.Null, childEnv,
            new UploadServices { ProcessRunner = runner, Delayer = new NoDelay() });
        var childLog = File.ReadAllText(spec.Arguments[spec.Arguments.ToList().IndexOf("--log-file") + 1]);
        return (true, runner.Specs.Count == 1, childLog, engine);
    }

    private static ITaskItem[] TypeFor(string kind) => new ITaskItem[] { new TaskItem(kind, new Dictionary<string, string> { ["Type"] = "tp" }) };

    [Fact]
    public void Detached_and_waiting_uploads_agree_when_only_the_kinds_present_have_a_type()
    {
        // Default kinds pdb;dsym;mapping, a type only for mapping, and only a mapping file on disk: nothing is missing.
        using var t = new TempDir();
        t.WriteText("out/mapping.txt", Builders.Mapping("agree1"));

        var waiting = WaitingRun(t, TypeFor("mapping"));
        var detached = DetachedRun(t, TypeFor("mapping"));

        Assert.True(waiting.Uploaded, waiting.Log);
        Assert.True(detached.Launched, detached.Log);   // not refused up front for the absent dsym and pdb kinds
        Assert.True(detached.Uploaded, detached.Log);
        Assert.Equal(waiting.Uploaded, detached.Uploaded);
    }

    [Fact]
    public void Detached_and_waiting_uploads_refuse_alike_and_visibly_when_a_kind_that_is_present_has_no_type()
    {
        // A type only for pdb, but the file on disk is a mapping file: both paths refuse, after discovery, with the same text.
        using var t = new TempDir();
        t.WriteText("out/mapping.txt", Builders.Mapping("agree2"));
        var refusal = UploadService.MissingTypeRefusal(new[] { Bugsee.Build.Discovery.SymbolKind.AndroidMapping });

        var waiting = WaitingRun(t, TypeFor("pdb"));
        var detached = DetachedRun(t, TypeFor("pdb"));

        Assert.False(waiting.Uploaded);
        Assert.False(detached.Uploaded);
        Assert.True(detached.Launched, detached.Log); // the child decides, like the waiting path
        Assert.Contains(refusal, detached.Log, StringComparison.Ordinal);
        Assert.Contains("Its log:", detached.Engine.All, StringComparison.Ordinal);
        // Visible in the build log (Normal importance, a warning with FailOnError), never a low-importance-only line;
        // and never a plain warning by default, which would fail -warnaserror builds.
        var line = Assert.Single(waiting.Engine.ImportedMessages, m => m.Text.Contains(refusal, StringComparison.Ordinal));
        Assert.NotEqual(MessageImportance.Low, line.Importance);
        Assert.StartsWith("BSYMW", line.Text, StringComparison.Ordinal);
        Assert.Empty(waiting.Engine.Warnings);
    }

    [Fact]
    public void The_dead_endpoint_guard_applies_to_the_detached_launch()
    {
        using var t = new TempDir();
        var launcher = new FakeLauncher();
        var env = GoodEnv().Set("BUGSEE_ENDPOINT", "https://api.example.com");
        Assert.True(Detached(new FakeEngine(), t, env, launcher, new FakeRunner()).Execute());
        Assert.Empty(launcher.Started);
    }

    [Fact]
    public void FailOnError_needs_a_result_so_it_waits_instead_of_detaching()
    {
        using var t = new TempDir();
        t.WriteText("mapping.txt", Builders.Mapping("d2"));
        var launcher = new FakeLauncher();
        var runner = new FakeRunner();
        var task = Detached(new FakeEngine(), t, GoodEnv(), launcher, runner);
        task.FailOnError = true;
        Assert.True(task.Execute());
        Assert.Empty(launcher.Started);
        Assert.Single(runner.Specs);
    }

    [Fact]
    public void A_failed_upload_is_a_message_by_default_and_fails_the_build_only_when_asked()
    {
        using var t = new TempDir();
        t.WriteText("mapping.txt", Builders.Mapping("u3"));
        var runner = new FakeRunner { Result = _ => new ProcessRunResult(true, 9) };

        var warn = new FakeEngine();
        Assert.True(Upload(warn, t, GoodEnv(), runner).Execute());
        Assert.Empty(warn.Warnings);
        Assert.Contains(warn.Messages, m => m.Contains("failed", StringComparison.Ordinal));
        Assert.Empty(warn.Errors);

        var strict = new FakeEngine();
        Assert.False(Upload(strict, t, GoodEnv(), runner, failOnError: true).Execute());
    }

    [Fact]
    public void A_refusal_is_a_low_importance_message_by_default_so_a_misconfigured_upload_never_breaks_a_customer_build()
    {
        using var t = new TempDir();
        t.WriteText("mapping.txt", Builders.Mapping("u4"));
        var engine = new FakeEngine();
        var env = new DictionaryEnvironment().Set("BUGSEE_APP_TOKEN", Fake.Token).Set("BUGSEE_ENDPOINT", Fake.Endpoint + "/v2");

        var task = Upload(engine, t, env, new FakeRunner());
        Assert.True(task.Execute());
        Assert.Empty(engine.Warnings);
        Assert.Empty(engine.Errors);
        Assert.Contains("BSYMR", engine.All, StringComparison.Ordinal);
        Assert.DoesNotContain(Fake.Token, engine.All, StringComparison.Ordinal);
    }

    [Fact]
    public void The_dead_endpoint_guard_applies_inside_the_task_too()
    {
        using var t = new TempDir();
        t.WriteText("mapping.txt", Builders.Mapping("u5"));
        var env = GoodEnv().Set("BUGSEE_ENDPOINT", "https://api.example.com");
        var runner = new FakeRunner();
        Assert.True(Upload(new FakeEngine(), t, env, runner).Execute());
        Assert.Empty(runner.Specs);
    }

    [Fact]
    public void An_unexpected_exception_is_logged_by_class_name_only()
    {
        using var t = new TempDir();
        t.WriteText("mapping.txt", Builders.Mapping("u6"));
        var engine = new FakeEngine();
        var runner = new FakeRunner { Result = _ => throw new InvalidOperationException("secret " + Fake.Token) };
        Assert.True(Upload(engine, t, GoodEnv(), runner).Execute());
        Assert.DoesNotContain(Fake.Token, engine.All, StringComparison.Ordinal);
        Assert.Contains("InvalidOperationException", engine.All, StringComparison.Ordinal);
    }

    [Fact]
    public void No_task_exposes_a_parameter_that_could_carry_a_token_value()
    {
        // A task parameter is recorded by binary logs and diagnostic logs. The credential is read from the environment
        // inside the task; only the NAME of the variable may be a parameter.
        foreach (var type in new[] { typeof(BugseeUploadSymbols), typeof(BugseeFindSymbols), typeof(BugseeEditProjectFile) })
        {
            foreach (var p in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                var n = p.Name;
                var suspicious = new[] { "token", "secret", "password", "credential", "apikey" }.Any(w => n.Contains(w, StringComparison.OrdinalIgnoreCase));
                if (suspicious)
                {
                    Assert.EndsWith("EnvironmentVariable", n, StringComparison.Ordinal);
                }
            }
        }
    }

    [Fact]
    public void EditProjectFile_applies_dry_runs_and_refuses_with_an_error_not_an_exception()
    {
        using var t = new TempDir();
        var path = t.WriteText("App.csproj", "<Project>\n</Project>\n");
        var engine = new FakeEngine();

        Assert.True(new BugseeEditProjectFile { BuildEngine = engine, File = path, DryRun = true }.Execute());
        Assert.Equal("<Project>\n</Project>\n", File.ReadAllText(path));
        Assert.Contains(engine.Messages, m => m.Contains("+   <PropertyGroup>", StringComparison.Ordinal) || m.Contains("+", StringComparison.Ordinal));

        Assert.True(new BugseeEditProjectFile { BuildEngine = engine, File = path }.Execute());
        Assert.Contains("bugsee:begin", File.ReadAllText(path), StringComparison.Ordinal);
        Assert.True(new BugseeEditProjectFile { BuildEngine = engine, File = path, Remove = true }.Execute());
        Assert.Equal("<Project>\n</Project>\n", File.ReadAllText(path));

        var bad = t.WriteText("Bad.csproj", "<Project>\n<A/></Project>\n");
        var e2 = new FakeEngine();
        Assert.False(new BugseeEditProjectFile { BuildEngine = e2, File = bad }.Execute());
        Assert.Single(e2.Errors);
        Assert.Contains("Bad.csproj", e2.Errors[0], StringComparison.Ordinal);
    }
}
