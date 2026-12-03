using System.Collections.Generic;
using System.Linq;
using BugseePlugin.Device.Smoke.Assertions;
using BugseePlugin.Device.Smoke.Evidence;
using Xunit;
using static BugseePlugin.Device.Smoke.Tests.Synth;

namespace BugseePlugin.Device.Smoke.Tests;

/// <summary>Every check must be able to fail: each test breaks exactly one thing in otherwise good evidence and expects exactly that check to fail.</summary>
public class SmokeAssertionTests
{
    private static IReadOnlyList<Check> Run(RunEvidence r, string native = Native) => SmokeAssertions.Run(r, native);

    private static void OnlyFails(IReadOnlyList<Check> checks, string name)
    {
        var failed = checks.Failed();
        Assert.True(failed.Any(c => c.Name == name), "expected " + name + " to fail:\n" + checks.Describe());
        Assert.True(failed.All(c => c.Name == name), "only " + name + " should fail:\n" + checks.Describe());
    }

    [Fact]
    public void Good_evidence_passes_everything()
    {
        var checks = Run(GoodSmoke());
        Assert.Empty(checks.Failed());
        Assert.True(checks.Count >= 15);
    }

    [Fact] public void Wrong_native_version_fails() => OnlyFails(Run(GoodSmoke(), "7.7.0"), "experiment.native-version");

    [Fact] public void Launch_not_launched_fails() => OnlyFails(Run(GoodSmoke(events: GoodSmokeEvents(launch: "\"Refused\""))), "experiment.launch-result");

    [Fact] public void Not_waited_until_launched_fails() => OnlyFails(Run(GoodSmoke(events: GoodSmokeEvents(launched: "false"))), "experiment.launched");

    [Fact]
    public void A_step_that_returned_false_fails()
    {
        var events = GoodSmokeEvents();
        events[events.FindIndex(e => e.Step == "breadcrumb")] = Ev("breadcrumb", "false");
        OnlyFails(Run(GoodSmoke(events: events)), "steps.breadcrumb");
    }

    [Fact] public void Missing_bug_bundle_fails_the_bundle_checks()
    {
        var checks = Run(new RunEvidence(GoodSmokeEvents(), new List<RecordedRequest> { Req(1, "POST", "/v2/sessions") }, new List<Bundle> { ErrorBundle() }, new List<System.Text.Json.JsonElement>(), true) { Nonce = Nonce });
        Assert.Contains(checks.Failed(), c => c.Name == "bundle.bug-present");
    }

    [Fact] public void Summary_of_another_run_fails() => OnlyFails(Run(GoodSmoke(bug: BugBundle(summary: "smoke-other"))), "bundle.bug-present");

    [Fact] public void Missing_label_fails() => OnlyFails(Run(GoodSmoke(bug: BugBundle(labels: "[\"smoke\"]"))), "bundle.labels");

    [Fact] public void Wrong_user_identifier_fails() => OnlyFails(Run(GoodSmoke(bug: BugBundle(email: "someone"))), "bundle.user-identifier");

    [Fact] public void User_event_twice_fails()
    {
        var bug = BugBundle();
        var files = new Dictionary<string, byte[]>(bug.Files) { ["a.events.user.json"] = B("{\"events\":[{\"name\":\"smoke-event\",\"params\":{\"nonce\":\"" + Nonce + "\"}},{\"name\":\"smoke-event\",\"params\":{\"nonce\":\"" + Nonce + "\"}}]}") };
        OnlyFails(Run(GoodSmoke(bug: new Bundle("x", files))), "bundle.event-once");
    }

    [Fact] public void Wrong_attribute_fails() => OnlyFails(Run(GoodSmoke(bug: BugBundle(attrValue: "x"))), "bundle.attribute");

    [Fact] public void Wrapper_type_not_dotnet_fails() => OnlyFails(Run(GoodSmoke(bug: BugBundle(wrapperType: "flutter"))), "bundle.wrapper-type");

    [Fact] public void Dollar_option_keys_leaking_into_options_fail() => OnlyFails(Run(GoodSmoke(bug: BugBundle(extraOption: ",\"com.bugsee.option.$$ENDPOINT\":\"x\""))), "bundle.no-dollar-option-keys");

    [Fact] public void Log_line_missing_fails() => OnlyFails(Run(GoodSmoke(bug: BugBundle(logMessage: "other"))), "bundle.log-once");

    [Fact] public void Breadcrumb_missing_fails() => OnlyFails(Run(GoodSmoke(bug: BugBundle(crumb: "x"))), "bundle.breadcrumb-once");

    [Fact] public void Trace_missing_fails() => OnlyFails(Run(GoodSmoke(bug: BugBundle(traceCount: 0))), "bundle.trace");

    [Fact] public void The_native_re_emit_of_a_trace_is_accepted() => Assert.Empty(Run(GoodSmoke(bug: BugBundle(traceCount: 1))).Failed());

    [Fact] public void Handled_exception_with_unhandled_flag_fails() => OnlyFails(Run(GoodSmoke(error: ErrorBundle(handled: false))), "exception.handled-carrier");

    [Fact] public void Handled_exception_without_dotnet_carrier_fails() => OnlyFails(Run(GoodSmoke(error: ErrorBundle(name: "java.lang.RuntimeException"))), "exception.handled-carrier");

    [Fact] public void Handled_exception_without_frames_fails() => OnlyFails(Run(GoodSmoke(error: ErrorBundle(reasonJson: "{\\\"name\\\":\\\"System.InvalidOperationException\\\",\\\"reason\\\":\\\"smoke handled exception " + Nonce + "\\\",\\\"frames\\\":[]}"))), "exception.handled-carrier");

    [Fact] public void Request_to_a_non_loopback_host_fails() => OnlyFails(Run(GoodSmoke(requests: new[] { Req(1, "POST", "/v2/sessions"), Req(2, "POST", "/v2/issues", "api.bugsee.com"), Req(3, "PUT", "/upload/1") })), "network.only-loopback");

    [Fact] public void No_session_request_fails() => OnlyFails(Run(GoodSmoke(requests: new[] { Req(2, "POST", "/v2/issues"), Req(3, "PUT", "/upload/1") })), "network.session-posted");

    [Fact] public void No_issue_request_fails() => OnlyFails(Run(GoodSmoke(requests: new[] { Req(1, "POST", "/v2/sessions") })), "network.issue-posted");
}

public class CrashAssertionTests
{
    private static void OnlyFails(IReadOnlyList<Check> checks, string name)
    {
        Assert.True(checks.Failed().Any(c => c.Name == name), "expected " + name + " to fail:\n" + checks.Describe());
        Assert.True(checks.Failed().All(c => c.Name == name), "only " + name + " should fail:\n" + checks.Describe());
    }

    private static List<AppEvent> NullEvents(bool nre = true, bool div = true, bool survived = true) => new()
    {
        Ev("launched"), Ev("caught-nre", nre ? "true" : "false"), Ev("caught-div0", div ? "true" : "false"), Ev("survived", survived ? "true" : "false"),
    };

    [Fact] public void Managed_null_good() => Assert.Empty(CrashAssertions.ManagedNullIsNotACrash(Run(NullEvents()), Run()).Failed());

    [Fact] public void Managed_null_not_caught_fails() => OnlyFails(CrashAssertions.ManagedNullIsNotACrash(Run(NullEvents(nre: false)), Run()), "null.caught");

    [Fact] public void Managed_null_process_died_fails() => OnlyFails(CrashAssertions.ManagedNullIsNotACrash(Run(NullEvents(), alive: false), Run()), "null.process-survived");

    [Fact] public void Managed_null_crash_bundle_on_relaunch_fails() => OnlyFails(CrashAssertions.ManagedNullIsNotACrash(Run(NullEvents()), Run(bundles: new[] { CrashBundle() })), "null.no-crash-report");

    [Fact] public void Managed_null_crash_issue_post_fails() => OnlyFails(CrashAssertions.ManagedNullIsNotACrash(Run(NullEvents()), Run(issueTypes: new[] { "crash" })), "null.no-crash-report");

    [Fact] public void Managed_null_crash_bundle_in_the_same_run_fails() => OnlyFails(CrashAssertions.ManagedNullIsNotACrash(Run(NullEvents(), bundles: new[] { CrashBundle() }), Run()), "null.no-crash-report");

    private static List<AppEvent> NativeEvents(bool returned = false) =>
        new List<AppEvent> { Ev("launched"), Ev("raising", "\"segv\""), }.Concat(returned ? new[] { Ev("returned-from-native-crash") } : new AppEvent[0]).ToList();

    [Fact] public void Native_crash_good() => Assert.Empty(CrashAssertions.NativeCrashIsReported(Run(NativeEvents(), alive: false), Run(bundles: new[] { CrashBundle() }, issueTypes: new[] { "crash" }), "SIGSEGV").Failed());

    [Fact] public void Native_crash_process_alive_fails() => OnlyFails(CrashAssertions.NativeCrashIsReported(Run(NativeEvents(), alive: true), Run(bundles: new[] { CrashBundle() }, issueTypes: new[] { "crash" }), "SIGSEGV"), "native.process-died");

    [Fact] public void Native_crash_returning_fails() => OnlyFails(CrashAssertions.NativeCrashIsReported(Run(NativeEvents(returned: true), alive: false), Run(bundles: new[] { CrashBundle() }, issueTypes: new[] { "crash" }), "SIGSEGV"), "native.process-died");

    [Fact] public void Native_crash_not_reported_fails() => OnlyFails(CrashAssertions.NativeCrashIsReported(Run(NativeEvents(), alive: false), Run(), "SIGSEGV"), "native.one-crash-report");

    [Fact] public void Native_crash_reported_twice_fails() => OnlyFails(CrashAssertions.NativeCrashIsReported(Run(NativeEvents(), alive: false), Run(bundles: new[] { CrashBundle(), CrashBundle("SIGSEGV") }, issueTypes: new[] { "crash", "crash" }), "SIGSEGV"), "native.one-crash-report");

    [Fact] public void Native_crash_wrong_signal_fails() => OnlyFails(CrashAssertions.NativeCrashIsReported(Run(NativeEvents(), alive: false), Run(bundles: new[] { CrashBundle("SIGABRT") }, issueTypes: new[] { "crash" }), "SIGSEGV"), "native.signal");

    [Fact] public void Native_crash_marked_handled_fails() => OnlyFails(CrashAssertions.NativeCrashIsReported(Run(NativeEvents(), alive: false), Run(bundles: new[] { CrashBundle(handled: true) }, issueTypes: new[] { "crash" }), "SIGSEGV"), "native.unhandled-ndk");
}

public class UiAssertionTests
{
    private static readonly string[] Secrets = { "SECRET-TEXT-123" };

    private static void OnlyFails(IReadOnlyList<Check> checks, string name)
    {
        Assert.True(checks.Failed().Any(c => c.Name == name), "expected " + name + " to fail:\n" + checks.Describe());
        Assert.True(checks.Failed().All(c => c.Name == name), "only " + name + " should fail:\n" + checks.Describe());
    }

    [Fact] public void Secure_view_good() => Assert.Empty(UiAssertions.SecureView(Run(bundles: new[] { ViewBundle(GoodTree) }), Secrets, "secure-entry").Failed());

    [Fact] public void Secret_text_anywhere_in_the_bundle_fails() => OnlyFails(UiAssertions.SecureView(Run(bundles: new[] { ViewBundle(GoodTree.Replace("\"native\"", "\"leak\":\"SECRET-TEXT-123\",\"native\"")) }), Secrets, "secure-entry"), "secure.no-secret-text");

    [Fact] public void Secure_entry_identifier_in_the_tree_fails() => OnlyFails(UiAssertions.SecureView(Run(bundles: new[] { ViewBundle(GoodTree.Replace("\\\"secure\\\":true", "\\\"secure\\\":true,\\\"automation_id\\\":\\\"secure-entry\\\"")) }), Secrets, "secure-entry"), "secure.no-identifier");

    [Fact] public void Secure_without_a_bundle_fails() => Assert.Contains(UiAssertions.SecureView(Run(), Secrets, "secure-entry").Failed(), c => c.Name == "secure.bundle-present");

    [Fact] public void Vh_good() => Assert.Empty(UiAssertions.ViewHierarchy(Run(bundles: new[] { ViewBundle(GoodTree) }), Secrets).Failed());

    [Fact] public void Vh_without_managed_tree_fails() => Assert.Contains(UiAssertions.ViewHierarchy(Run(bundles: new[] { ViewBundle("{\"version\":3,\"events\":[{\"native\":\"{}\"}]}") }), Secrets).Failed(), c => c.Name == "vh.managed-tree");

    [Fact] public void Vh_with_text_content_fails() => OnlyFails(UiAssertions.ViewHierarchy(Run(bundles: new[] { ViewBundle(GoodTree.Replace("\"native\"", "\"t\":\"SECRET-TEXT-123\",\"native\"")) }), Secrets), "vh.no-text-content");

    [Fact] public void Vh_not_maui_fails() => OnlyFails(UiAssertions.ViewHierarchy(Run(bundles: new[] { ViewBundle(GoodTree.Replace("maui", "other")) }), Secrets), "vh.managed-tree");
}


public class SecurePixelAssertionTests
{
    private static RunEvidence With(int groundTruth, int report) => Synth.Run().WithSecurePixels(new SecurePixels(groundTruth, report));

    [Fact] public void Hidden_in_report_passes() => Assert.Empty(UiAssertions.SecurePixelsHidden(With(170000, 0)).Failed());

    [Fact] public void Visible_in_report_fails() => Assert.Contains(UiAssertions.SecurePixelsHidden(With(170000, 17000)).Failed(), c => c.Name == "secure.pixels-hidden");

    [Fact] public void Secure_view_not_on_screen_fails_the_experiment() => Assert.Contains(UiAssertions.SecurePixelsHidden(With(0, 0)).Failed(), c => c.Name == "secure.pixels-experiment");

    [Fact] public void Missing_analysis_fails() => Assert.Contains(UiAssertions.SecurePixelsHidden(Synth.Run()).Failed(), c => c.Name == "secure.pixels-experiment");
}


public class SecureVideoAssertionTests
{
    private static RunEvidence With(int truth = 160000, int frames = 5, int leaking = 0, int masked = 5, int content = 5, int maxMagenta = 0, bool lastMasked = true) =>
        Synth.Run().WithSecureVideo(new SecureVideo(truth, frames, leaking, masked, content, maxMagenta, lastMasked));

    [Fact] public void Masked_video_passes() => Assert.Empty(UiAssertions.SecureVideoHidden(With()).Failed());

    [Fact] public void A_leaking_frame_fails() => Assert.Contains(UiAssertions.SecureVideoHidden(With(leaking: 1, masked: 4, maxMagenta: 9000)).Failed(), c => c.Name == "secure.video-hidden");

    [Fact] public void Secret_colour_pixels_in_a_frame_fail_even_below_the_leak_fraction() => Assert.Contains(UiAssertions.SecureVideoHidden(With(maxMagenta: 500)).Failed(), c => c.Name == "secure.video-hidden");

    [Fact] public void A_rect_that_never_turns_black_fails() => Assert.Contains(UiAssertions.SecureVideoHidden(With(masked: 0, lastMasked: false)).Failed(), c => c.Name == "secure.video-masked");

    [Fact] public void A_rect_not_black_in_the_last_frame_fails() => Assert.Contains(UiAssertions.SecureVideoHidden(With(masked: 3, lastMasked: false)).Failed(), c => c.Name == "secure.video-masked");

    [Fact] public void Too_few_frames_fail_the_experiment() => Assert.Contains(UiAssertions.SecureVideoHidden(With(frames: 2, masked: 2)).Failed(), c => c.Name == "secure.video-experiment");

    [Fact] public void An_all_black_video_fails_the_experiment() => Assert.Contains(UiAssertions.SecureVideoHidden(With(content: 0)).Failed(), c => c.Name == "secure.video-experiment");

    [Fact] public void Secure_view_not_on_the_device_screen_fails_the_experiment() => Assert.Contains(UiAssertions.SecureVideoHidden(With(truth: 0)).Failed(), c => c.Name == "secure.video-experiment");

    [Fact] public void Missing_analysis_fails_the_experiment() => Assert.Contains(UiAssertions.SecureVideoHidden(Synth.Run()).Failed(), c => c.Name == "secure.video-experiment");
}


/// <summary>The iOS profile: the same evidence rules, minus what the iOS SDK legitimately does differently (see docs/facade/verification.md).</summary>
public class IosProfileAssertionTests
{
    private const string EndpointOption = ",\"com.bugsee.option.$$ENDPOINT\":\"http://127.0.0.1:8197\"";
    private static readonly string[] Secrets = { "SECRET-TEXT-123" };
    private const string ProtectedNode = "\"id\":\"secure-entry\",\"options\":{\"frame\":[16,61,288,34],\"bugsee_protected_view\":true},";
    private const string UnprotectedNode = "\"id\":\"secure-entry\",\"options\":{\"frame\":[16,61,288,34]},";

    private static RunEvidence IosSmoke(Bundle? bug = null) => Synth.GoodSmoke(bug: bug).WithoutErrorBundles();

    [Fact] public void The_endpoint_override_option_is_allowed_on_ios_only()
    {
        var run = Synth.GoodSmoke(bug: Synth.BugBundle(extraOption: EndpointOption));
        Assert.Contains(SmokeAssertions.Run(run, Synth.Native).Failed(), c => c.Name == "bundle.no-dollar-option-keys");
        Assert.DoesNotContain(SmokeAssertions.Run(run, Synth.Native, DevicePlatform.Ios).Failed(), c => c.Name == "bundle.no-dollar-option-keys");
    }

    [Fact] public void Any_other_dollar_key_still_fails_on_ios() =>
        Assert.Contains(SmokeAssertions.Run(Synth.GoodSmoke(bug: Synth.BugBundle(extraOption: ",\"com.bugsee.option.$$TOKEN\":\"x\"")), Synth.Native, DevicePlatform.Ios).Failed(), c => c.Name == "bundle.no-dollar-option-keys");

    [Fact] public void The_handled_exception_carrier_is_not_asserted_on_ios_the_simulator_files_none() =>
        Assert.Empty(SmokeAssertions.Run(Synth.GoodSmoke(error: Synth.ErrorBundle(reasonJson: "{}", handled: false)), Synth.Native, DevicePlatform.Ios).Failed().Where(c => c.Name == "exception.handled-carrier"));

    [Fact] public void Android_profile_still_requires_the_carrier() =>
        Assert.Contains(SmokeAssertions.Run(Synth.GoodSmoke(error: Synth.ErrorBundle(reasonJson: "{}", handled: false)), Synth.Native).Failed(), c => c.Name == "exception.handled-carrier");

    [Fact] public void A_protected_native_node_with_the_identifier_passes_on_ios() =>
        Assert.Empty(UiAssertions.SecureView(Synth.Run(bundles: new[] { Synth.ViewBundle(Synth.GoodTree.Replace("\"native\"", ProtectedNode + "\"native\"")) }), Secrets, "secure-entry", DevicePlatform.Ios).Failed());

    [Fact] public void An_unprotected_native_node_with_the_identifier_fails_on_ios() =>
        Assert.Contains(UiAssertions.SecureView(Synth.Run(bundles: new[] { Synth.ViewBundle(Synth.GoodTree.Replace("\"native\"", UnprotectedNode + "\"native\"")) }), Secrets, "secure-entry", DevicePlatform.Ios).Failed(), c => c.Name == "secure.no-identifier");

    [Fact] public void The_same_protected_node_still_fails_on_android() =>
        Assert.Contains(UiAssertions.SecureView(Synth.Run(bundles: new[] { Synth.ViewBundle(Synth.GoodTree.Replace("\"native\"", ProtectedNode + "\"native\"")) }), Secrets, "secure-entry").Failed(), c => c.Name == "secure.no-identifier");

    [Fact] public void An_ios_tree_without_the_identifier_passes() =>
        Assert.Empty(UiAssertions.SecureView(Synth.Run(bundles: new[] { Synth.ViewBundle(Synth.GoodTree) }), Secrets, "secure-entry", DevicePlatform.Ios).Failed());
}
