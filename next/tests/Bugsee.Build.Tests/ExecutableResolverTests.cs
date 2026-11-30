using System;
using System.Collections.Generic;
using System.Linq;
using Bugsee.Build.Upload;
using Xunit;

namespace Bugsee.Build.Tests;

public class ExecutableResolverTests
{
    private static readonly string[] Args = { "upload", "--type", "t", "C:\\out dir\\app.pdb" };
    private const string Npm = "C:\\Users\\me\\AppData\\Roaming\\npm";

    private static ResolvedCommand? Resolve(string exe, IReadOnlyList<string> args, string? path, string? pathExt, params string[] existing) =>
        ExecutableResolver.Resolve(exe, args, true, path, pathExt, "C:\\Windows\\System32\\cmd.exe", p => existing.Contains(p, StringComparer.OrdinalIgnoreCase));

    [Fact]
    public void Off_Windows_the_command_is_unchanged()
    {
        var r = ExecutableResolver.Resolve("bugsee-cli", Args, false, "/usr/bin", null, null, _ => true)!;
        Assert.Equal("bugsee-cli", r.FileName);
        Assert.Null(r.RawArguments);
        Assert.Equal(Args, r.Arguments);
    }

    [Fact]
    public void A_bare_name_is_found_on_PATH_as_cmd_and_runs_through_cmd_exe_with_quoted_arguments()
    {
        var r = Resolve("bugsee-cli", Args, "C:\\Windows;" + Npm, ".com;.exe;.bat;.cmd", Npm + "\\bugsee-cli.cmd", Npm + "\\bugsee-cli")!;
        Assert.Equal("C:\\Windows\\System32\\cmd.exe", r.FileName);
        Assert.Empty(r.Arguments);
        Assert.Equal("/d /v:off /s /c \"\"" + Npm + "\\bugsee-cli.cmd\" \"upload\" \"--type\" \"t\" \"C:\\out dir\\app.pdb\"\"", r.RawArguments);
    }

    [Fact]
    public void An_exe_is_started_directly_and_PATHEXT_order_decides_between_matches()
    {
        var r = Resolve("bugsee-cli", Args, Npm, ".exe;.cmd", Npm + "\\bugsee-cli.cmd", Npm + "\\bugsee-cli.exe")!;
        Assert.Equal(Npm + "\\bugsee-cli.exe", r.FileName);
        Assert.Null(r.RawArguments);
        Assert.Equal(Args, r.Arguments);
    }

    [Fact]
    public void A_name_with_an_extension_or_a_directory_is_resolved_too_and_an_extensionless_file_is_not_startable()
    {
        var withExt = Resolve("x.cmd", Args, Npm, ".exe;.cmd", Npm + "\\x.cmd")!;
        Assert.Contains("\"" + Npm + "\\x.cmd\"", withExt.RawArguments, StringComparison.Ordinal);
        var direct = Resolve(Npm + "\\x", Args, null, ".exe;.cmd", Npm + "\\x.cmd")!;
        Assert.Contains("\"" + Npm + "\\x.cmd\"", direct.RawArguments, StringComparison.Ordinal);
        var onlyShellScript = Resolve("x", Args, Npm, ".exe;.cmd", Npm + "\\x")!;
        Assert.Equal("x", onlyShellScript.FileName); // not found: passed through unchanged
        Assert.Null(onlyShellScript.RawArguments);
    }

    [Theory]
    [InlineData("a\"b")]
    [InlineData("100%")]
    [InlineData("a\r\nb")]
    public void An_argument_cmd_exe_would_still_interpret_refuses_the_batch_launch(string bad)
    {
        Assert.Null(Resolve("bugsee-cli", new[] { "upload", bad }, Npm, ".exe;.cmd", Npm + "\\bugsee-cli.cmd"));
    }

    [Theory]
    [InlineData("a & calc")]
    [InlineData("a | b > c")]
    [InlineData("^(x)")]
    public void Shell_metacharacters_stay_inside_quotes_and_are_not_interpreted(string text)
    {
        var r = Resolve("bugsee-cli", new[] { text }, Npm, ".exe;.cmd", Npm + "\\bugsee-cli.cmd")!;
        Assert.EndsWith(" \"" + text + "\"\"", r.RawArguments, StringComparison.Ordinal);
    }

    [Fact]
    public void A_trailing_backslash_is_doubled_so_it_cannot_escape_the_closing_quote()
    {
        var r = Resolve("bugsee-cli", new[] { "C:\\dir\\" }, Npm, ".exe;.cmd", Npm + "\\bugsee-cli.cmd")!;
        Assert.EndsWith("\"C:\\dir\\\\\"\"", r.RawArguments, StringComparison.Ordinal);
    }

    [Fact]
    public async System.Threading.Tasks.Task The_transport_hands_the_runner_a_spec_for_the_resolved_command()
    {
        var runner = new FakeRunner();
        var transport = new CliUploadTransport(runner, new CliContract("bugsee-cli-not-installed", "T", "E"), new Uri(Fake.Endpoint), new Bugsee.Build.Safety.Secret(Fake.Token));
        var item = new UploadItem(default, "p", "n", 1, null, false, "tp");
        Assert.Equal(AttemptKind.Success, (await transport.AttemptAsync(item, default)).Kind);
        // Not installed anywhere: passed through unchanged, so a start failure is reported by the runner, not by guessing.
        Assert.Equal("bugsee-cli-not-installed", Assert.Single(runner.Specs).FileName);
    }
}
