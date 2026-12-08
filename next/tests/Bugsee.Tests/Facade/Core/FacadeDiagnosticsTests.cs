using BugseePlugin.Internal.Facade.Core;
using Xunit;

namespace BugseePlugin.Tests.Facade.Core;

public class FacadeDiagnosticsTests
{
    [Fact]
    public void WarnIsPrefixedAndCaptured()
    {
        using var log = FacadeDiagnostics.Capture();
        FacadeDiagnostics.Warn("something happened");
        Assert.Equal("Bugsee: something happened", Assert.Single(log.Messages));
    }

    [Fact]
    public void WarnOnceKeepsTheFirstOnly()
    {
        using var log = FacadeDiagnostics.Capture();
        FacadeDiagnostics.WarnOnce("k", "first");
        FacadeDiagnostics.WarnOnce("k", "second");
        FacadeDiagnostics.WarnOnce("other", "third");
        Assert.Equal(new[] { "Bugsee: first", "Bugsee: third" }, log.Messages);
    }

    [Fact]
    public void CapturesDoNotSeeEachOther()
    {
        using var outer = FacadeDiagnostics.Capture();
        using (var inner = FacadeDiagnostics.Capture())
        {
            FacadeDiagnostics.Warn("inner only");
            Assert.Single(inner.Messages);
        }
        Assert.Empty(outer.Messages);
    }

    [Fact]
    public void WarnOnceStateIsPerCapture()
    {
        using (var a = FacadeDiagnostics.Capture())
        {
            FacadeDiagnostics.WarnOnce("k", "x");
            Assert.Single(a.Messages);
        }
        using var b = FacadeDiagnostics.Capture();
        FacadeDiagnostics.WarnOnce("k", "x");
        Assert.Single(b.Messages);
    }
}
