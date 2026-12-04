using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Safety;
using Xunit;

namespace BugseePlugin.Tests.Facade.Core;

/// <summary>The composition root and the seam pattern (worked example: INativeCore).</summary>
public class FacadeRuntimeTests
{
    [Fact]
    public void PlainNet8HasNoPlatformAndIsNotSupported()
    {
        // This test project runs on the plain net8.0 build of the library: no platform factory is compiled in.
        var runtime = new FacadeRuntime();
        Assert.Null(runtime.Platform);
        Assert.False(runtime.IsSupported);
        Assert.IsType<NeutralNativeCore>(runtime.Core);
    }

    [Theory]
    [InlineData(NativePlatform.Android)]
    [InlineData(NativePlatform.Ios)]
    public void ASeamThatNamesAPlatformMakesTheRuntimeSupported(object platformValue)
    {
        var platform = (NativePlatform)platformValue;
        var fake = new FakeNativeCore(platform);
        var runtime = new FacadeRuntime(fake);
        Assert.Equal(platform, runtime.Platform);
        Assert.True(runtime.IsSupported);
        Assert.Same(fake, runtime.Core);
    }

    [Fact]
    public void OverrideReplacesCurrentForTheScopeOnly()
    {
        var before = FacadeRuntime.Current;
        var replacement = new FacadeRuntime(new FakeNativeCore(NativePlatform.Android));
        using (FacadeRuntime.Override(replacement))
        {
            Assert.Same(replacement, FacadeRuntime.Current);
        }
        Assert.Same(before, FacadeRuntime.Current);
    }

    [Fact]
    public void CurrentIsOneProcessWideInstance()
    {
        Assert.Same(FacadeRuntime.Current, FacadeRuntime.Current);
    }

    [Fact]
    public void NoteDroppedOnTheNeutralPlatformWarnsOncePerProcess()
    {
        using var log = FacadeDiagnostics.Capture();
        var runtime = new FacadeRuntime();
        runtime.NoteDropped("Event");
        runtime.NoteDropped("Trace");
        var line = Assert.Single(log.Messages);
        Assert.Contains("Event", line);
        Assert.Contains("IsSupported", line);
    }

    [Fact]
    public void NoteDroppedOnASupportedPlatformSaysNothing()
    {
        using var log = FacadeDiagnostics.Capture();
        new FacadeRuntime(new FakeNativeCore(NativePlatform.Ios)).NoteDropped("Event");
        Assert.Empty(log.Messages);
    }
}
