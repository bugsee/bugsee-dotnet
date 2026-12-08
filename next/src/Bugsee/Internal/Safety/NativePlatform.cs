namespace BugseePlugin.Internal.Safety;

/// <summary>
/// The native SDK a rule applies to. Shared primitive of the managed privacy/report/options core.
/// Not public API; the facade will hide it.
/// </summary>
internal enum NativePlatform
{
    Android = 0,
    Ios = 1,
}

/// <summary>
/// One native enum member and its internal numeric value. Values cross the bridge by value, never by ordinal
/// (workbook 8.5). Not public API; the facade will hide it.
/// </summary>
internal readonly record struct NativeEnumEntry(NativePlatform Platform, string EnumName, string Member, long Value);
