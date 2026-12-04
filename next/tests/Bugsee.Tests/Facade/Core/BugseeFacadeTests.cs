using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Safety;
using Xunit;

namespace BugseePlugin.Tests.Facade.Core;

/// <summary>The public skeleton on the plain net8.0 build and over fakes (design rules 3 and 9).</summary>
public class BugseeFacadeTests
{
    [Fact]
    public void IsSupportedIsFalseOnPlainNet8()
    {
        Assert.False(Bugsee.IsSupported);
    }

    [Fact]
    public void IsSupportedReadsTheSeamForEachPlatform()
    {
        using (FacadeRuntime.Override(new FacadeRuntime(new FakeNativeCore(NativePlatform.Android))))
        {
            Assert.True(Bugsee.IsSupported);
        }
        using (FacadeRuntime.Override(new FacadeRuntime(new FakeNativeCore(NativePlatform.Ios))))
        {
            Assert.True(Bugsee.IsSupported);
        }
    }

    [Fact]
    public void AThrowingNativeSeamNeverReachesTheApp()
    {
        using var log = FacadeDiagnostics.Capture();
        var fake = new FakeNativeCore(NativePlatform.Android) { ThrowOnRead = true };
        using (FacadeRuntime.Override(new FacadeRuntime(fake)))
        {
            Assert.False(Bugsee.IsSupported);
        }
        Assert.True(fake.Reads > 0);
        var line = Assert.Single(log.Messages);
        Assert.Contains("IsSupported", line);
        Assert.DoesNotContain("SECRET", line);
    }

    [Fact]
    public void TheInstanceFormAgreesWithTheStaticForm()
    {
        var instance = Bugsee.GetInstance();
        Assert.Same(instance, Bugsee.GetInstance());
        Assert.Equal(Bugsee.IsSupported, instance.IsSupported);
        using (FacadeRuntime.Override(new FacadeRuntime(new FakeNativeCore(NativePlatform.Ios))))
        {
            Assert.True(instance.IsSupported);
        }
    }
}
