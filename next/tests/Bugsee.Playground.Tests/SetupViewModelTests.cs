using Bugsee.Playground.Core;
using Xunit;

namespace Bugsee.Playground.Tests;

public class SetupViewModelTests
{
    private const string A = "00000000-0000-4000-8000-0000000000a1";
    private const string B = "00000000-0000-4000-8000-0000000000b2";

    private static SetupViewModel Vm(PlaygroundPlatform p = PlaygroundPlatform.Android, SavedConfig? saved = null, BuildTimeConfig? build = null) =>
        new(p, saved ?? new SavedConfig(), build);

    [Fact]
    public void An_empty_token_cannot_launch_and_says_so()
    {
        var vm = Vm();
        Assert.Equal(TokenState.Empty, vm.TokenState);
        Assert.False(vm.CanLaunch);
    }

    [Fact]
    public void A_pasted_uuid_is_valid_whatever_its_case_or_padding()
    {
        var vm = Vm();
        vm.Token = "  " + A.ToUpperInvariant() + " ";
        Assert.Equal(TokenState.Valid, vm.TokenState);
        Assert.True(vm.CanLaunch);
    }

    [Fact]
    public void Text_that_is_not_a_uuid_is_invalid()
    {
        var vm = Vm();
        vm.Token = "BGSAPT:" + A;
        Assert.Equal(TokenState.Invalid, vm.TokenState);
        Assert.NotNull(vm.TokenMessage);
        Assert.False(vm.CanLaunch);
    }

    [Fact]
    public void The_field_starts_from_the_token_of_the_current_platform()
    {
        var saved = new SavedConfig { IosToken = A, AndroidToken = B };
        Assert.Equal(A, Vm(PlaygroundPlatform.Ios, saved).Token);
        Assert.Equal(B, Vm(PlaygroundPlatform.Android, saved).Token);
    }

    [Fact]
    public void A_saved_token_wins_over_the_build_time_one_and_an_empty_one_is_prefilled_from_it()
    {
        var build = BuildTimeConfig.Parse($"{{\"androidToken\":\"{B}\",\"endpoint\":\"https://bugsee.example.com\"}}");
        Assert.Equal(B, Vm(build: build).Token);
        Assert.Equal("https://bugsee.example.com", Vm(build: build).Endpoint);
        Assert.Equal(A, Vm(saved: new SavedConfig { AndroidToken = A }, build: build).Token);
    }

    [Fact]
    public void A_cleared_endpoint_stays_cloud_even_with_a_build_time_endpoint()
    {
        var build = BuildTimeConfig.Parse("{\"endpoint\":\"https://bugsee.example.com\"}");
        Assert.Equal(string.Empty, Vm(saved: new SavedConfig { Endpoint = string.Empty }, build: build).Endpoint);
        Assert.Equal("https://saved.example.com", Vm(saved: new SavedConfig { Endpoint = "https://saved.example.com" }, build: build).Endpoint);
    }

    [Fact]
    public void A_valid_scan_fills_the_token_and_clears_the_message()
    {
        var vm = Vm();
        vm.Token = "junk";
        Assert.True(vm.ApplyScan("BGSAPT:" + A.ToUpperInvariant()));
        Assert.Equal(A, vm.Token);
        Assert.Null(vm.ScanMessage);
    }

    [Fact]
    public void A_foreign_scan_keeps_the_old_token_and_shows_the_fixed_message()
    {
        var vm = Vm(saved: new SavedConfig { AndroidToken = A });
        Assert.False(vm.ApplyScan("https://example.com"));
        Assert.Equal(A, vm.Token);
        Assert.Equal("Not a Bugsee app token", vm.ScanMessage);
    }

    [Fact]
    public void A_bad_endpoint_blocks_launch_and_exposes_the_validator_message()
    {
        var vm = Vm();
        vm.Token = A;
        vm.Endpoint = "http://bugsee.example.com";
        Assert.False(vm.CanLaunch);
        Assert.Equal(EndpointError.InsecureHttp, vm.EndpointResult.Error);
        Assert.NotNull(vm.EndpointMessage);
        vm.Endpoint = "";
        Assert.True(vm.CanLaunch);
        Assert.Null(vm.EndpointMessage);
    }

    [Fact]
    public void Advanced_rows_ignore_blank_rows_and_reject_duplicates_and_value_without_key()
    {
        var vm = Vm();
        vm.Token = A;
        var blank = vm.AddAdvanced();
        Assert.True(vm.CanLaunch);
        blank.Value = "1";
        Assert.False(vm.CanLaunch);
        Assert.NotNull(blank.Error);
        blank.Key = "com.bugsee.option.x";
        Assert.True(vm.CanLaunch);
        var dup = vm.AddAdvanced();
        dup.Key = "com.bugsee.option.x";
        dup.Value = "2";
        Assert.False(vm.CanLaunch);
        vm.RemoveAdvanced(dup);
        Assert.True(vm.CanLaunch);
    }

    [Fact]
    public void ToConfig_writes_the_normalised_token_for_this_platform_only_and_keeps_the_rest()
    {
        var saved = new SavedConfig { IosToken = A, EverLaunched = true, AutoLaunchNextStart = true };
        var vm = Vm(PlaygroundPlatform.Android, saved);
        vm.Token = " " + B.ToUpperInvariant();
        vm.Endpoint = " https://bugsee.example.com/ ";
        vm.Common.Video = false;
        vm.AddAdvanced().Key = "";
        var row = vm.AddAdvanced();
        row.Key = "com.bugsee.option.k";
        row.Value = "7";
        var c = vm.ToConfig(saved);
        Assert.Equal(B, c.AndroidToken);
        Assert.Equal(A, c.IosToken);
        Assert.Equal("https://bugsee.example.com", c.Endpoint);
        Assert.False(c.Common.Video);
        Assert.Equal("7", Assert.Single(c.Advanced).Value);
        Assert.True(c.EverLaunched);
        Assert.True(c.AutoLaunchNextStart);
        Assert.NotSame(saved, c);
        Assert.Equal(A, saved.IosToken);
    }

    [Fact]
    public void ToConfig_throws_when_the_form_is_not_valid() =>
        Assert.Throws<InvalidOperationException>(() => Vm().ToConfig(new SavedConfig()));

    [Fact]
    public void Existing_advanced_entries_load_as_rows()
    {
        var saved = new SavedConfig();
        saved.Advanced["k"] = "v";
        var vm = Vm(saved: saved);
        var row = Assert.Single(vm.Advanced);
        Assert.Equal(("k", "v"), (row.Key, row.Value));
    }

    [Fact]
    public void The_mismatch_warning_needs_a_build_time_token_that_differs_from_the_typed_one()
    {
        var build = BuildTimeConfig.Parse("{\"androidToken\":\"22222222-0000-4000-8000-000000000002\"}");
        var vm = Vm(build: build);
        Assert.Null(vm.MismatchWarning);
        vm.Token = "11111111-0000-4000-8000-000000000001";
        Assert.Contains("22222222", vm.MismatchWarning);
        Assert.Contains("11111111", vm.MismatchWarning);
        Assert.Null(Vm().MismatchWarning);
    }
}
