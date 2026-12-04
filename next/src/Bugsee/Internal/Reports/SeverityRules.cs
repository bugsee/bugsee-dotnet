using System;
using BugseePlugin.Internal.Safety;

namespace BugseePlugin.Internal.Reports;

/// <summary>
/// Report severity value rules (workbook 8.4.1, 8.4.2, 8.5). Severity crosses as the native VALUE 1..5, never an
/// ordinal and never a name. Not public API; the facade will hide it.
/// </summary>
internal static class SeverityRules
{
    public const int Min = 1;
    public const int Max = 5;

    /// <summary>
    /// Maps what the native getter returned to the managed value. iOS 0 means "unset" and maps to null, NEVER to a
    /// level (an untouched iOS report ships severity 0; the iOS SDK now seeds a default at creation but 0 remains
    /// possible for a report rebuilt from disk, so the mapping stays). Any value outside 1..5 is treated as unset on
    /// both platforms.
    /// </summary>
    public static int? FromNative(NativePlatform platform, int nativeValue) =>
        nativeValue >= Min && nativeValue <= Max ? nativeValue : (int?)null;

    /// <summary>
    /// Validates a managed value before it crosses. The iOS setter silently ignores anything outside 1..5 (0
    /// included) and only logs, so the wrapper must fail visibly itself. The message does not echo the value.
    /// </summary>
    public static int ToNative(NativePlatform platform, int managedValue)
    {
        if (managedValue < Min || managedValue > Max)
        {
            throw new ArgumentOutOfRangeException(nameof(managedValue), "Severity must be between 1 and 5.");
        }
        return managedValue;
    }

    /// <summary>The native enum member name for a managed value on one platform (they differ at 1).</summary>
    public static string NativeMemberName(NativePlatform platform, int managedValue)
    {
        ToNative(platform, managedValue);
        return NativeEnumTable.MemberName(platform, NativeEnumTable.SeverityEnumName(platform), managedValue)
            ?? throw new InvalidOperationException("Severity table has no row for this value.");
    }
}
