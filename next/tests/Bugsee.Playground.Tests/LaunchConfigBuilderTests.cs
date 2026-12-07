using Bugsee.Playground.Core;
using BugseePlugin;
using Xunit;

namespace Bugsee.Playground.Tests;

public class LaunchConfigBuilderTests
{
    [Fact]
    public void Each_platform_gets_its_own_options_type()
    {
        Assert.IsType<AndroidLaunchOptions>(LaunchConfigBuilder.Build(new SavedConfig(), PlaygroundPlatform.Android));
        Assert.IsType<IOSLaunchOptions>(LaunchConfigBuilder.Build(new SavedConfig(), PlaygroundPlatform.Ios));
    }

    [Fact]
    public void Common_options_map_onto_the_facade_launch_options()
    {
        var c = new SavedConfig();
        c.Common.Video = false;
        c.Common.Network = false;
        c.Common.Logs = false;
        c.Common.Breadcrumbs = false;
        c.Common.Crash = false;
        c.Common.Hang = false;
        c.Common.WifiOnly = true;
        c.Common.DurationSeconds = 30;
        c.Common.MaxDataSizeMb = 100;
        var o = LaunchConfigBuilder.Build(c, PlaygroundPlatform.Ios);
        Assert.False(o.VideoEnabled);
        Assert.False(o.MonitorNetwork);
        Assert.False(o.CaptureLogs);
        Assert.False(o.CaptureBreadcrumbs);
        Assert.False(o.CrashReport);
        Assert.False(o.DetectHang);
        Assert.True(o.WifiOnlyUpload);
        Assert.Equal(30, o.MaxRecordingTime);
        Assert.Equal(100, o.MaxDataSize);
    }

    [Fact]
    public void Booleans_are_always_sent_numbers_only_when_set()
    {
        var sent = LaunchConfigBuilder.Build(new SavedConfig(), PlaygroundPlatform.Ios).SerializeOptions();
        Assert.Equal(true, sent["VideoEnabled"]);
        Assert.Equal(false, sent["WifiOnlyUpload"]);
        Assert.DoesNotContain("MaxRecordingTime", sent.Keys);
        Assert.DoesNotContain("MaxDataSize", sent.Keys);
        Assert.DoesNotContain("Endpoint", sent.Keys);
    }

    [Fact]
    public void The_log_level_is_an_Android_option()
    {
        var c = new SavedConfig();
        c.Common.LogLevel = BugseeLogLevel.Warning;
        var android = (AndroidLaunchOptions)LaunchConfigBuilder.Build(c, PlaygroundPlatform.Android);
        Assert.Equal(BugseeLogLevel.Warning, android.LogLevel);
        Assert.DoesNotContain("LogLevel", LaunchConfigBuilder.Build(c, PlaygroundPlatform.Ios).SerializeOptions().Keys);
    }

    [Fact]
    public void A_valid_endpoint_is_applied_normalised_and_empty_means_cloud()
    {
        var c = new SavedConfig { Endpoint = " https://bugsee.example.com/ " };
        Assert.Equal("https://bugsee.example.com", LaunchConfigBuilder.Build(c, PlaygroundPlatform.Android).Endpoint);
        Assert.Null(LaunchConfigBuilder.Build(new SavedConfig(), PlaygroundPlatform.Android).Endpoint);
    }

    [Fact]
    public void An_invalid_endpoint_throws_rather_than_silently_using_the_cloud()
    {
        var c = new SavedConfig { Endpoint = "http://bugsee.example.com" };
        var ex = Assert.Throws<ArgumentException>(() => LaunchConfigBuilder.Build(c, PlaygroundPlatform.Ios));
        Assert.Contains("http", ex.Message);
    }

    [Fact]
    public void Advanced_options_go_through_SetCustomOption_with_typed_values()
    {
        var c = new SavedConfig();
        c.Advanced["com.bugsee.option.a"] = "true";
        c.Advanced["com.bugsee.option.b"] = " 42 ";
        c.Advanced["com.bugsee.option.c"] = "1.5";
        c.Advanced["com.bugsee.option.d"] = "hello";
        c.Advanced[""] = "ignored";
        c.Advanced["com.bugsee.option.empty"] = "  ";
        var sent = LaunchConfigBuilder.Build(c, PlaygroundPlatform.Android).SerializeOptions();
        Assert.Equal(true, sent["com.bugsee.option.a"]);
        Assert.Equal(42, sent["com.bugsee.option.b"]);
        Assert.Equal(1.5, sent["com.bugsee.option.c"]);
        Assert.Equal("hello", sent["com.bugsee.option.d"]);
        Assert.DoesNotContain("", sent.Keys);
        Assert.DoesNotContain("com.bugsee.option.empty", sent.Keys);
    }

    [Theory]
    [InlineData("true", true)]
    [InlineData("FALSE", false)]
    [InlineData("7", 7)]
    [InlineData("-3", -3)]
    [InlineData("3000000000", 3000000000L)]
    [InlineData("0.25", 0.25)]
    [InlineData("abc", "abc")]
    [InlineData(" spaced ", "spaced")]
    [InlineData("1e400", "1e400")]
    public void ParseOptionValue_types_the_text(string text, object expected) => Assert.Equal(expected, LaunchConfigBuilder.ParseOptionValue(text));

    [Fact]
    public void An_empty_value_has_no_typed_form() => Assert.Null(LaunchConfigBuilder.ParseOptionValue("   "));
}
