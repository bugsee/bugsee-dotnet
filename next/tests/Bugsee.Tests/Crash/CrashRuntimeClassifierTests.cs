using BugseePlugin.Internal.Crash;
using Xunit;

namespace BugseePlugin.Tests.Crash;

public class CrashRuntimeClassifierTests
{
    [Fact]
    public void TheMonoProbeWinsWhateverDynamicCodeSays()
    {
        Assert.Equal(CrashRuntime.Mono, CrashRuntimeClassifier.Classify(true, true));
        Assert.Equal(CrashRuntime.Mono, CrashRuntimeClassifier.Classify(true, false));
    }

    [Fact]
    public void NotMonoWithDynamicCodeIsCoreClrAndWithoutItIsNativeAot()
    {
        Assert.Equal(CrashRuntime.CoreClr, CrashRuntimeClassifier.Classify(false, true));
        Assert.Equal(CrashRuntime.NativeAot, CrashRuntimeClassifier.Classify(false, false));
    }

    [Fact]
    public void AFailedProbeIsUnknownNeverAGuess()
    {
        Assert.Equal(CrashRuntime.Unknown, CrashRuntimeClassifier.Classify(null, true));
        Assert.Equal(CrashRuntime.Unknown, CrashRuntimeClassifier.Classify(null, false));
    }

    [Fact]
    public void TheHostTestRunIsCoreClr()
    {
        Assert.Equal(CrashRuntime.CoreClr, CrashRuntimeDetector.Detect());
    }
}
