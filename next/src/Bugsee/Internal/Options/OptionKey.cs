using System;
using BugseePlugin.Internal.Safety;

namespace BugseePlugin.Internal.Options;

/// <summary>Which native SDKs accept a key (workbook 9.5). Flags.</summary>
[Flags]
internal enum OptionPlatforms
{
    None = 0,
    Android = 1,
    Ios = 2,
    Both = Android | Ios,
}

internal enum OptionValueType
{
    Boolean = 0,
    Int,
    Float,
    String,
    Enum,
    Map,
}

/// <summary>Android artefact that registers the key.</summary>
internal enum AndroidModule
{
    /// <summary>Not an Android key.</summary>
    None = 0,
    Core,
    /// <summary>Registered only when the bugsee-android-ndk artefact is present.</summary>
    Ndk,
}

/// <summary>
/// One launch option key with the platforms that accept it. Instances come only from <see cref="OptionKeys"/>.
/// Not public API; the facade will hide it.
/// </summary>
internal sealed record OptionKey(
    string Key,
    OptionValueType ValueType,
    OptionPlatforms Platforms,
    AndroidModule AndroidModule,
    bool Hidden)
{
    public bool IsAcceptedBy(NativePlatform platform) =>
        (Platforms & (platform == NativePlatform.Android ? OptionPlatforms.Android : OptionPlatforms.Ios)) != 0;
}
