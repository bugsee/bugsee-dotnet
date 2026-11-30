using System;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Facade.Privacy;
using BugseePlugin.Tests.Facade.Data;
using Xunit;

namespace BugseePlugin.Tests.Facade.Privacy;

/// <summary>
/// Plan K4: the native-view secure APIs are public only on the platform builds (BugseePlugin.Platforms.BugseeSecureViews, one-line
/// forwarders); the argument handling lives here, under Internal, so the host tests reach it.
/// </summary>
public class PlatformSecureViewTests
{
    [Fact]
    public void AViewAWebViewAndAnActivityTypeAreForwardedAndNativesAnswerIsReturned()
    {
        var fake = new FakePrivacy();
        var view = new object();
        var web = new object();
        using (P3Runtime.With(privacy: fake))
        {
            var rt = FacadeRuntime.Current;
            Assert.True(PrivacyOperations.AddSecureView(rt, view));
            Assert.True(PrivacyOperations.AddSecureWebView(rt, web));
            Assert.True(PrivacyOperations.AddSecureActivity(rt, typeof(string)));
            Assert.Equal(new object[] { view, web, typeof(string) }, fake.Views);
            Assert.True(PrivacyOperations.RemoveSecureView(rt, view));
            Assert.DoesNotContain(view, fake.Views);
            fake.Answer = false;
            Assert.False(PrivacyOperations.AddSecureView(rt, new object()));
        }
    }

    [Fact]
    public void ANullArgumentIsRejectedWithoutReachingNative()
    {
        using var log = FacadeDiagnostics.Capture();
        var fake = new FakePrivacy();
        using (P3Runtime.With(privacy: fake))
        {
            var rt = FacadeRuntime.Current;
            Assert.False(PrivacyOperations.AddSecureView(rt, null));
            Assert.False(PrivacyOperations.RemoveSecureView(rt, null));
            Assert.False(PrivacyOperations.AddSecureWebView(rt, null));
            Assert.False(PrivacyOperations.AddSecureActivity(rt, null));
        }
        Assert.Empty(fake.Calls);
        Assert.Equal(4, log.Messages.Count);
    }

    [Fact]
    public void WithoutANativeSdkTheyAreDroppedWithOneWarning()
    {
        using var log = FacadeDiagnostics.Capture();
        using (P3Runtime.With(platform: null))
        {
            var rt = FacadeRuntime.Current;
            Assert.False(PrivacyOperations.AddSecureView(rt, new object()));
            Assert.False(PrivacyOperations.AddSecureActivity(rt, typeof(string)));
        }
        Assert.Contains("no native Bugsee SDK", Assert.Single(log.Messages));
    }
}
