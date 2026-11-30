using System;
using System.Runtime.CompilerServices;

namespace BugseePlugin.Internal.Crash;

/// <summary>The managed runtime that owns the process's hardware-fault handlers.</summary>
internal enum CrashRuntime
{
    Unknown = 0,
    Mono = 1,
    CoreClr = 2,
    NativeAot = 3,
}

/// <summary>Runtime classification. The probe is Sentry's (<c>Type.GetType("Mono.RuntimeStructs")</c>).</summary>
internal static class CrashRuntimeClassifier
{
    /// <summary>
    /// <paramref name="hasMonoRuntimeStructs"/> is null when the probe itself failed (the answer is then Unknown: never guess).
    /// CoreCLR and NativeAOT differ by whether dynamic code is supported.
    /// </summary>
    public static CrashRuntime Classify(bool? hasMonoRuntimeStructs, bool dynamicCodeSupported)
    {
        if (hasMonoRuntimeStructs is null)
        {
            return CrashRuntime.Unknown;
        }
        if (hasMonoRuntimeStructs.Value)
        {
            return CrashRuntime.Mono;
        }
        return dynamicCodeSupported ? CrashRuntime.CoreClr : CrashRuntime.NativeAot;
    }
}

/// <summary>Thin, untestable-on-a-device wrapper: reads the two facts and classifies. Never throws.</summary>
internal static class CrashRuntimeDetector
{
    public static CrashRuntime Detect()
    {
        bool? mono;
        try
        {
            mono = Type.GetType("Mono.RuntimeStructs") != null;
        }
        catch (Exception)
        {
            mono = null;
        }
        return CrashRuntimeClassifier.Classify(mono, RuntimeFeature.IsDynamicCodeSupported);
    }
}
