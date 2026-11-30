using System;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Facade.Data;
using BugseePlugin.Internal.Facade.Privacy;
using BugseePlugin.Internal.Safety;
using BugseePlugin.Tests.Facade.Core;

namespace BugseePlugin.Tests.Facade.Data;

/// <summary>Makes a runtime with the P3 fakes current for this async flow (parallel tests stay isolated).</summary>
internal static class P3Runtime
{
    public static IDisposable With(INativeData? data = null, NativePlatform? platform = NativePlatform.Android, INativePrivacy? privacy = null)
    {
        var rt = new FacadeRuntime(new FakeNativeCore(platform));
        if (data != null)
        {
            rt.UseData(data);
        }
        if (privacy != null)
        {
            rt.UsePrivacy(privacy);
        }
        return FacadeRuntime.Override(rt);
    }
}
