using Bugsee.Playground.Core;
using Xunit;

namespace Bugsee.Playground.Tests;

public class CrashActionsTests
{
    public static IEnumerable<object[]> Kinds => Enum.GetValues<CrashKind>().Select(k => new object[] { k });

    [Fact]
    public void Every_kind_is_listed_once() =>
        Assert.Equal(Enum.GetValues<CrashKind>().OrderBy(k => k), CrashActions.All.OrderBy(k => k));

    [Theory, MemberData(nameof(Kinds))]
    public void Every_trigger_is_destructive_and_has_a_distinct_id(CrashKind kind)
    {
        var d = CrashActions.For(kind);
        Assert.True(d.Destructive);
        Assert.StartsWith("errors.", d.Id);
        Assert.Equal(1, CrashActions.All.Count(k => CrashActions.For(k).Id == d.Id));
    }

    [Theory, MemberData(nameof(Kinds))]
    public void Crashes_say_to_reopen_the_app_and_the_hang_names_its_duration(CrashKind kind)
    {
        var expect = CrashActions.For(kind).Expect;
        if (kind == CrashKind.Hang)
        {
            Assert.Contains("6 seconds", expect);
            Assert.Contains("DetectHang", expect);
        }
        else
        {
            Assert.Contains("reopen the app to send the report", expect);
        }
    }

    [Fact]
    public void Segv_expect_says_it_is_outside_the_default_mask_and_needs_CrashSignals()
    {
        var d = CrashActions.For(CrashKind.NativeSegv);
        Assert.Contains("NativeCrash.Raise(\"segv\")", d.CallText);
        Assert.Contains("not in the default crash mask", d.Expect);
        Assert.Contains("CrashSignals", d.Expect);
    }

    [Fact]
    public void Abrt_expect_says_it_is_in_the_default_mask()
    {
        var d = CrashActions.For(CrashKind.NativeAbrt);
        Assert.Contains("NativeCrash.Raise(\"abrt\")", d.CallText);
        Assert.Contains("in the default crash mask", d.Expect);
        Assert.DoesNotContain("not in the default", d.Expect);
    }

    [Fact]
    public void The_background_thread_crash_does_not_use_the_main_thread()
    {
        Assert.Contains("new Thread", CrashActions.For(CrashKind.BackgroundThread).CallText);
        Assert.Contains("Dispatch", CrashActions.For(CrashKind.Managed).CallText);
    }

    [Fact]
    public void Only_the_ndk_crash_is_android_only()
    {
        foreach (var kind in CrashActions.All)
        {
            Assert.True(CrashActions.IsSupported(kind, PlaygroundPlatform.Android));
            Assert.Equal(kind != CrashKind.AndroidNdk, CrashActions.IsSupported(kind, PlaygroundPlatform.Ios));
        }
    }
}
