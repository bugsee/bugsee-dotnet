using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;

namespace Bugsee.Build.Tests;

internal static class RepoPaths
{
    public static string NextRoot { get; } = Find();

    private static string Find()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "versions.json"))) return dir.FullName;
            dir = dir.Parent;
        }
        throw new InvalidOperationException("versions.json not found above the test output directory");
    }
}

/// <summary>
/// Runs a REAL `dotnet build` on a fixture project that imports Bugsee.Symbols.props/targets, so the task assembly is
/// executed inside MSBuild (UsingTask, parameter binding, item flow). Upload is always dry-run or skipped here: no
/// token is real, no endpoint is live, and the dead-endpoint guard variable is set for every child.
/// </summary>
public class MsBuildIntegrationTests : IDisposable
{
    private readonly TempDir _work = new();
    private readonly string _buildDir = Path.Combine(RepoPaths.NextRoot, "src", "Bugsee.Build", "build") + Path.DirectorySeparatorChar;

    public void Dispose() => _work.Dispose();

    private string Fixture(string name = "proj")
    {
        var src = Path.Combine(AppContext.BaseDirectory, "Fixtures", "ImportProject");
        var dst = _work.Combine(name);
        Directory.CreateDirectory(dst);
        foreach (var f in Directory.GetFiles(src)) File.Copy(f, Path.Combine(dst, Path.GetFileName(f)));
        return Path.Combine(dst, "ImportProject.csproj");
    }

    private (int Exit, string Output) Dotnet(string project, IDictionary<string, string?> env, params string[] args)
    {
        var dotnet = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet";
        var psi = new ProcessStartInfo(dotnet) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(project)! };
        foreach (var a in new[] { "msbuild", project, "-nologo", "-v:n", "-restore", "-p:BugseeSymbolsDir=" + _buildDir, "-p:BugseeBuildTaskAssembly=" + typeof(Bugsee.Build.SymbolTool).Assembly.Location }.Concat(args))
            psi.ArgumentList.Add(a);
        psi.Environment["MSBUILDDISABLENODEREUSE"] = "1";
        psi.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
        psi.Environment["DOTNET_NOLOGO"] = "1";
        psi.Environment.Remove("BUGSEE_APP_TOKEN");
        psi.Environment.Remove("BUGSEE_ENDPOINT");
        psi.Environment["BUGSEE_TOOL_DEAD_ENDPOINT_ONLY"] = "1"; // workbook 10.6.3a, also for this child
        foreach (var kv in env)
        {
            if (kv.Value == null) psi.Environment.Remove(kv.Key); else psi.Environment[kv.Key] = kv.Value;
        }
        using var p = Process.Start(psi)!;
        var stdout = p.StandardOutput.ReadToEndAsync();
        var stderr = p.StandardError.ReadToEndAsync();
        Assert.True(p.WaitForExit(240_000), "dotnet msbuild timed out");
        return (p.ExitCode, stdout.Result + stderr.Result);
    }

    private static readonly Dictionary<string, string?> NoEnv = new();

    [Fact]
    public void A_release_build_runs_the_task_inside_msbuild_and_plans_the_matching_pdb()
    {
        var project = Fixture();
        var (exit, output) = Dotnet(project, NoEnv, "-p:Configuration=Release", "-p:BugseeSymbolUploadDryRun=true");

        Assert.True(exit == 0, output);
        Assert.Contains("Would upload ManagedPdb 'ImportProject.pdb'", output, StringComparison.Ordinal);
        Assert.Contains("Dry run: nothing was uploaded.", output, StringComparison.Ordinal);
    }

    [Fact]
    public void A_non_core_msbuild_skips_the_upload_with_one_message_instead_of_loading_the_net8_task()
    {
        // MSBuildRuntimeType is reserved, so the guard reads BugseeMSBuildIsCore (defaulting from it); false simulates VS's full MSBuild.
        var env = new Dictionary<string, string?> { ["BUGSEE_APP_TOKEN"] = Fake.Token, ["BUGSEE_ENDPOINT"] = Fake.Endpoint };
        var (exit, output) = Dotnet(Fixture(), env, "-p:Configuration=Release", "-p:BugseeMSBuildIsCore=false", "-p:BugseeBuildTaskAssembly=" + Path.Combine(_work.Path, "missing.dll"));
        Assert.True(exit == 0, output);
        Assert.Equal(1, Count(output, "Bugsee symbol upload was skipped: this MSBuild is not .NET Core MSBuild"));
        Assert.DoesNotContain("MSB4062", output, StringComparison.Ordinal);
    }

    [Fact]
    public void A_core_msbuild_older_than_the_net8_sdk_skips_the_upload_with_one_message_instead_of_loading_the_net8_task()
    {
        // MSBuildVersion is reserved, so the guard reads BugseeMSBuildVersion (defaulting from it); 17.4 is the .NET 7 SDK's MSBuild.
        var env = new Dictionary<string, string?> { ["BUGSEE_APP_TOKEN"] = Fake.Token, ["BUGSEE_ENDPOINT"] = Fake.Endpoint };
        var (exit, output) = Dotnet(Fixture(), env, "-p:Configuration=Release", "-p:BugseeMSBuildVersion=17.4.1",
            "-p:BugseeBuildTaskAssembly=" + Path.Combine(_work.Path, "missing.dll"));
        Assert.True(exit == 0, output);
        Assert.Equal(1, Count(output, "Bugsee symbol upload was skipped: this MSBuild (17.4.1) is older than 17.8 (the .NET 8 SDK)"));
        Assert.Equal(0, Count(output, "Bugsee symbol upload was skipped: this MSBuild is not .NET Core MSBuild"));
        Assert.DoesNotContain("MSB4062", output, StringComparison.Ordinal);
    }

    [Fact]
    public void The_on_demand_targets_are_also_guarded_to_core_msbuild()
    {
        var xml = File.ReadAllText(Path.Combine(_buildDir, "Bugsee.Symbols.targets"));
        foreach (var name in new[] { "BugseeSymbols_Upload", "BugseeSymbols_Find", "BugseeSymbols_AddBlock", "BugseeSymbols_RemoveBlock" })
        {
            var i = xml.IndexOf("<Target Name=\"" + name + "\"", StringComparison.Ordinal);
            Assert.True(i >= 0, name);
            var tag = xml.Substring(i, xml.IndexOf('>', i) - i);
            Assert.Contains("$(BugseeMSBuildIsCore)", tag, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void A_debug_build_does_not_upload_unless_opted_in()
    {
        var project = Fixture();
        var (exit, output) = Dotnet(project, NoEnv, "-p:Configuration=Debug", "-p:BugseeSymbolUploadDryRun=true");
        Assert.Equal(0, exit);
        Assert.DoesNotContain("Would upload", output, StringComparison.Ordinal);

        var (exit2, output2) = Dotnet(project, NoEnv, "-p:Configuration=Debug", "-p:BugseeSymbolUploadDryRun=true", "-p:BugseeSymbolUploadInDebug=true");
        Assert.Equal(0, exit2);
        Assert.Contains("Would upload ManagedPdb", output2, StringComparison.Ordinal);
    }

    [Fact]
    public void Opting_out_disables_the_step()
    {
        var (exit, output) = Dotnet(Fixture(), NoEnv, "-p:Configuration=Release", "-p:BugseeUploadSymbols=false", "-p:BugseeSymbolUploadDryRun=true");
        Assert.Equal(0, exit);
        Assert.DoesNotContain("Would upload", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Without_a_token_a_release_build_logs_one_skip_line_and_succeeds_without_warnings()
    {
        var (exit, output) = Dotnet(Fixture(), NoEnv, "-p:Configuration=Release");
        Assert.True(exit == 0, output);
        Assert.Contains("No app token is configured; symbol upload was skipped.", output, StringComparison.Ordinal);
        Assert.Equal(1, Count(output, "symbol upload was skipped"));
        Assert.DoesNotContain("BSYM", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Without_a_token_a_build_with_no_pdb_logs_one_skip_line_and_no_bugsee_warning()
    {
        // DebugType=embedded: discovery would warn "no symbol files"; with no token it must not even run.
        var (exit, output) = Dotnet(Fixture("embedded"), NoEnv, "-p:Configuration=Release", "-p:DebugType=embedded", "-p:MSBuildTreatWarningsAsErrors=true");
        Assert.True(exit == 0, output);
        Assert.Equal(1, Count(output, "symbol upload was skipped"));
        Assert.DoesNotContain("BSYM", output, StringComparison.Ordinal);
        Assert.DoesNotContain("No symbol files", output, StringComparison.Ordinal);
    }

    [Fact]
    public void With_a_token_the_build_starts_the_upload_in_the_background_and_does_not_wait_for_it()
    {
        // The tool path does not exist: the launch fails fast and warns once; the build never fails and never prints the token.
        var env = new Dictionary<string, string?> { ["BUGSEE_APP_TOKEN"] = Fake.Token, ["BUGSEE_ENDPOINT"] = Fake.Endpoint };
        var project = Fixture("detached");
        File.WriteAllText(Path.Combine(Path.GetDirectoryName(project)!, "Directory.Build.targets"),
            "<Project><ItemGroup><BugseeSymbolUploadType Include=\"pdb\" Type=\"fake-type\" /></ItemGroup></Project>");
        var (exit, output) = Dotnet(project, env, "-p:Configuration=Release", "-p:BugseeSymbolKinds=pdb",
            "-p:BugseeUploadCliTokenVariable=FAKE_T", "-p:BugseeUploadCliEndpointVariable=FAKE_E", "-p:BugseeSymbolsTool=" + _work.Combine("no-such-tool"));
        Assert.True(exit == 0, output);
        Assert.Contains("was not started", output, StringComparison.Ordinal);
        Assert.DoesNotContain(Fake.Token, output, StringComparison.Ordinal);
    }

    [Fact]
    public void The_default_detached_upload_reports_a_configuration_refusal_in_the_build_log()
    {
        var env = new Dictionary<string, string?> { ["BUGSEE_APP_TOKEN"] = Fake.Token, ["BUGSEE_ENDPOINT"] = Fake.Endpoint };
        var (exit, output) = Dotnet(Fixture("defaults"), env, "-p:Configuration=Release", "-p:BugseeSymbolsTool=" + _work.Combine("no-such-tool"), "-v:d");
        Assert.True(exit == 0, output);
        Assert.Contains("BSYMR", output, StringComparison.Ordinal);
        Assert.DoesNotContain("started in the background", output, StringComparison.Ordinal);
        Assert.DoesNotContain(Fake.Token, output, StringComparison.Ordinal);
    }

    [Fact]
    public void An_unconfigured_cli_contract_does_not_fail_a_warnaserror_build()
    {
        var env = new Dictionary<string, string?> { ["BUGSEE_APP_TOKEN"] = Fake.Token, ["BUGSEE_ENDPOINT"] = Fake.Endpoint };
        foreach (var wait in new[] { "false", "true" })
        {
            var (exit, output) = Dotnet(Fixture("werror" + wait), env, "-p:Configuration=Release", "-warnaserror",
                "-p:BugseeSymbolUploadWait=" + wait, "-p:BugseeSymbolsTool=" + _work.Combine("no-such-tool"), "-v:d");
            Assert.True(exit == 0, output);
            Assert.Contains("BSYMR", output, StringComparison.Ordinal);
            Assert.DoesNotContain("warning BSYMR", output, StringComparison.Ordinal);
        }
    }

    private (int Exit, string Output) WerrorBuild(string name, bool wait, string targetsItems, params string[] extra)
    {
        var env = new Dictionary<string, string?> { ["BUGSEE_APP_TOKEN"] = Fake.Token, ["BUGSEE_ENDPOINT"] = Fake.Endpoint };
        var project = Fixture(name);
        File.WriteAllText(Path.Combine(Path.GetDirectoryName(project)!, "Directory.Build.targets"),
            "<Project><ItemGroup><BugseeSymbolUploadType Include=\"pdb\" Type=\"fake-type\" />" + targetsItems + "</ItemGroup></Project>");
        var args = new List<string> { "-p:Configuration=Release", "-warnaserror", "-p:BugseeSymbolKinds=pdb", "-p:BugseeSymbolUploadWait=" + (wait ? "true" : "false"),
            "-p:BugseeUploadCliTokenVariable=FAKE_T", "-p:BugseeUploadCliEndpointVariable=FAKE_E" };
        args.AddRange(extra);
        return Dotnet(project, env, args.ToArray());
    }

    private void AssertNoBsymWarning(int exit, string output, string expectedText)
    {
        Assert.True(exit == 0, output);
        Assert.Contains(expectedText, output, StringComparison.Ordinal);
        Assert.DoesNotContain("warning BSYM", output, StringComparison.Ordinal);
        Assert.DoesNotContain("error BSYM", output, StringComparison.Ordinal);
        Assert.DoesNotContain(Fake.Token, output, StringComparison.Ordinal);
    }

    [Fact]
    public void A_failed_detached_launch_does_not_fail_a_warnaserror_build()
    {
        var (exit, output) = WerrorBuild("werror-launch", wait: false, "", "-p:BugseeSymbolsTool=" + _work.Combine("no-such-tool"));
        AssertNoBsymWarning(exit, output, "was not started");
    }

    [Fact]
    public void A_failed_upload_does_not_fail_a_warnaserror_build()
    {
        var (exit, output) = WerrorBuild("werror-upload", wait: true, "", "-p:BugseeUploadCli=" + _work.Combine("no-such-cli"));
        AssertNoBsymWarning(exit, output, "failed");
    }

    [Fact]
    public void No_symbol_files_found_does_not_fail_a_warnaserror_build()
    {
        var (exit, output) = WerrorBuild("werror-empty", wait: true, "", "-p:DebugType=embedded", "-p:BugseeUploadCli=" + _work.Combine("no-such-cli"));
        AssertNoBsymWarning(exit, output, "No symbol files were found");
    }

    [Fact]
    public void A_discovery_warning_does_not_fail_a_warnaserror_build()
    {
        var missing = _work.Combine("missing-extra.pdb");
        var (exit, output) = WerrorBuild("werror-discovery", wait: true, "<BugseeSymbolFile Include=\"" + missing + "\" />", "-p:BugseeUploadCli=" + _work.Combine("no-such-cli"));
        AssertNoBsymWarning(exit, output, "BSYMW");
    }

    [Fact]
    public void With_fail_on_error_the_failure_is_still_an_error()
    {
        var (exit, output) = WerrorBuild("werror-strict", wait: true, "", "-p:BugseeUploadCli=" + _work.Combine("no-such-cli"), "-p:BugseeSymbolUploadFailOnError=true");
        Assert.NotEqual(0, exit);
        Assert.Contains("BSYME", output, StringComparison.Ordinal);
    }

    [Fact]
    public void A_misconfigured_upload_never_warns_by_default_and_fails_the_build_only_on_request_and_never_prints_the_token()
    {
        var env = new Dictionary<string, string?> { ["BUGSEE_APP_TOKEN"] = Fake.Token, ["BUGSEE_ENDPOINT"] = Fake.Endpoint };
        // The CLI contract names are deliberately unset: the upload is refused, not guessed.
        var (exit, output) = Dotnet(Fixture(), env, "-p:Configuration=Release", "-p:BugseeSymbolUploadWait=true", "-v:d");
        Assert.True(exit == 0, output);
        Assert.Contains("BSYMR", output, StringComparison.Ordinal);
        Assert.DoesNotContain(Fake.Token, output, StringComparison.Ordinal);

        var (exitStrict, outputStrict) = Dotnet(Fixture("strict"), env, "-p:Configuration=Release", "-p:BugseeSymbolUploadFailOnError=true");
        Assert.NotEqual(0, exitStrict);
        Assert.Contains("BSYME", outputStrict, StringComparison.Ordinal);
        Assert.DoesNotContain(Fake.Token, outputStrict, StringComparison.Ordinal);
    }

    /// <summary>The fixture turned into a two-TFM library: one outer (cross-targeting) build plus one inner build per TFM.</summary>
    private string MultiTargetFixture(string name)
    {
        var project = Fixture(name);
        var xml = File.ReadAllText(project)
            .Replace("<OutputType>Exe</OutputType>", "<OutputType>Library</OutputType>", StringComparison.Ordinal)
            .Replace("<TargetFramework>net8.0</TargetFramework>", "<TargetFrameworks>net8.0;netstandard2.0</TargetFrameworks>", StringComparison.Ordinal);
        Assert.Contains("<TargetFrameworks>", xml, StringComparison.Ordinal);
        File.WriteAllText(project, xml);
        File.WriteAllText(Path.Combine(Path.GetDirectoryName(project)!, "Directory.Build.targets"),
            "<Project><ItemGroup><BugseeSymbolUploadType Include=\"pdb\" Type=\"fake-type\" /></ItemGroup></Project>");
        return project;
    }

    private static List<string> Lines(string output, string marker) =>
        output.Split('\n').Select(l => l.Trim()).Where(l => l.Contains(marker, StringComparison.Ordinal)).ToList();

    [Fact]
    public void A_multi_targeted_project_launches_one_upload_per_target_framework_and_none_for_the_outer_build()
    {
        if (OperatingSystem.IsWindows()) return; // the stand-in tool below is a Unix binary; CI runs on macOS
        var env = new Dictionary<string, string?> { ["BUGSEE_APP_TOKEN"] = Fake.Token, ["BUGSEE_ENDPOINT"] = Fake.Endpoint };
        var project = MultiTargetFixture("multi");
        // A tool that starts and exits: every launch logs "started in the background ... Its log: <path>", and the default
        // log path is $(IntermediateOutputPath), so each line names the build that launched it (obj/Release/<tfm>/ or,
        // for the outer build, obj/Release/).
        var (exit, output) = Dotnet(project, env, "-p:Configuration=Release", "-p:BugseeSymbolKinds=pdb",
            "-p:BugseeUploadCliTokenVariable=FAKE_T", "-p:BugseeUploadCliEndpointVariable=FAKE_E", "-p:BugseeSymbolsTool=/usr/bin/true");
        Assert.True(exit == 0, output);

        var launches = Lines(output, "Symbol upload started in the background")
            .Select(l => l.Substring(l.IndexOf("Its log: ", StringComparison.Ordinal) + "Its log: ".Length))
            .Select(p => p.Replace('\\', '/'))
            .Select(p => p.Substring(p.LastIndexOf("/multi/", StringComparison.Ordinal) + "/multi/".Length)) // the temp dir may be reached through a symlink (/var -> /private/var)
            .OrderBy(p => p, StringComparer.Ordinal)
            .ToList();
        Assert.Equal(new[] { "obj/Release/net8.0/bugsee-symbols-upload.log", "obj/Release/netstandard2.0/bugsee-symbols-upload.log" }, launches);
        Assert.DoesNotContain(Fake.Token, output, StringComparison.Ordinal);
    }

    [Fact]
    public void A_test_project_does_not_upload_in_a_release_build()
    {
        // A solution-level `dotnet test -c Release` must not start one upload per test project that references the package.
        if (OperatingSystem.IsWindows()) return; // the stand-in tool below is a Unix binary; CI runs on macOS
        var env = new Dictionary<string, string?> { ["BUGSEE_APP_TOKEN"] = Fake.Token, ["BUGSEE_ENDPOINT"] = Fake.Endpoint };
        var (exit, output) = Dotnet(Fixture("tests"), env, "-p:Configuration=Release", "-p:IsTestProject=true", "-p:BugseeSymbolKinds=pdb",
            "-p:BugseeUploadCliTokenVariable=FAKE_T", "-p:BugseeUploadCliEndpointVariable=FAKE_E", "-p:BugseeSymbolsTool=/usr/bin/true");
        Assert.True(exit == 0, output);
        Assert.Equal(0, Count(output, "Symbol upload started in the background"));
        Assert.Equal(0, Count(output, "Bugsee symbol upload was skipped"));
    }

    [Fact]
    public void A_multi_targeted_project_on_non_core_msbuild_says_skipped_once_per_target_framework_and_not_for_the_outer_build()
    {
        var env = new Dictionary<string, string?> { ["BUGSEE_APP_TOKEN"] = Fake.Token, ["BUGSEE_ENDPOINT"] = Fake.Endpoint };
        var (exit, output) = Dotnet(MultiTargetFixture("multi-notcore"), env, "-p:Configuration=Release", "-p:BugseeMSBuildIsCore=false",
            "-p:BugseeBuildTaskAssembly=" + Path.Combine(_work.Path, "missing.dll"));
        Assert.True(exit == 0, output);
        Assert.Equal(2, Count(output, "Bugsee symbol upload was skipped: this MSBuild is not .NET Core MSBuild"));
    }

    [Fact]
    public void The_find_target_lists_items_with_metadata()
    {
        var project = Fixture();
        var (exit, output) = Dotnet(project, NoEnv, "-p:Configuration=Release", "-t:Build;BugseeSymbols_Find", "-p:BugseeUploadSymbols=false");
        Assert.True(exit == 0, output);
        Assert.Contains("ManagedPdb ImportProject.pdb id=", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Enable_and_disable_are_explicit_targets_that_round_trip_the_project_file_byte_for_byte()
    {
        var project = Fixture();
        var original = File.ReadAllBytes(project);

        var (e0, dry) = Dotnet(project, NoEnv, "-t:BugseeSymbols_AddBlock", "-p:BugseeEditDryRun=true");
        Assert.True(e0 == 0, dry);
        Assert.Equal(original, File.ReadAllBytes(project));
        Assert.Contains("+ ", dry, StringComparison.Ordinal);

        var (e1, on) = Dotnet(project, NoEnv, "-t:BugseeSymbols_AddBlock");
        Assert.True(e1 == 0, on);
        Assert.Contains("bugsee:begin symbols v1", File.ReadAllText(project), StringComparison.Ordinal);

        var (e2, off) = Dotnet(project, NoEnv, "-t:BugseeSymbols_RemoveBlock");
        Assert.True(e2 == 0, off);
        Assert.Equal(original, File.ReadAllBytes(project));
    }

    [Fact]
    public void A_normal_build_never_edits_the_project_file()
    {
        var project = Fixture();
        var original = File.ReadAllBytes(project);
        Dotnet(project, NoEnv, "-p:Configuration=Release");
        Assert.Equal(original, File.ReadAllBytes(project));
    }

    private static int Count(string text, string what)
    {
        var n = 0;
        for (var i = text.IndexOf(what, StringComparison.Ordinal); i >= 0; i = text.IndexOf(what, i + 1, StringComparison.Ordinal)) n++;
        return n;
    }
}
