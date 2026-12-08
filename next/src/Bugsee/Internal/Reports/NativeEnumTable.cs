using System;
using System.Collections.Generic;
using System.Linq;
using BugseePlugin.Internal.Safety;

namespace BugseePlugin.Internal.Reports;

/// <summary>
/// The ONE table of native enum values the report proxy crosses by value (workbook 8.5.1: never by ordinal).
///
/// FIXTURE, TO BE REPLACED BY EXTRACTION. The rows below are a transcription of what the pinned SDKs declare; a
/// transcription is exactly what workbook 8.5.2 forbids as a source of truth, so tests/Bugsee.Tests/Reports compares
/// every row with a table extracted by script from the pinned sources (Reports/Fixtures/native-enums.txt: Android
/// tag v7.7.0, iOS 7.2.0 shipped header) and fails on any drift, in either direction, on both platforms (8.5.3).
/// When extraction moves into the build, <see cref="Entries"/> is the single hook to generate. IssueSeverity differs
/// BY NAME at 1 (Android VeryLow, iOS Low) and agrees by value, which is why callers use the numeric value.
/// Not public API; the facade will hide it.
/// </summary>
internal static class NativeEnumTable
{
    public const string AndroidSeverityEnum = "IssueSeverity";
    public const string IosSeverityEnum = "BugseeSeverityLevel";

    // FIXTURE ROWS (see summary).
    public static IReadOnlyList<NativeEnumEntry> Entries { get; } = new[]
    {
        new NativeEnumEntry(NativePlatform.Android, AndroidSeverityEnum, "VeryLow", 1),
        new NativeEnumEntry(NativePlatform.Android, AndroidSeverityEnum, "Medium", 2),
        new NativeEnumEntry(NativePlatform.Android, AndroidSeverityEnum, "High", 3),
        new NativeEnumEntry(NativePlatform.Android, AndroidSeverityEnum, "Critical", 4),
        new NativeEnumEntry(NativePlatform.Android, AndroidSeverityEnum, "Blocker", 5),
        new NativeEnumEntry(NativePlatform.Ios, IosSeverityEnum, "Low", 1),
        new NativeEnumEntry(NativePlatform.Ios, IosSeverityEnum, "Medium", 2),
        new NativeEnumEntry(NativePlatform.Ios, IosSeverityEnum, "High", 3),
        new NativeEnumEntry(NativePlatform.Ios, IosSeverityEnum, "Critical", 4),
        new NativeEnumEntry(NativePlatform.Ios, IosSeverityEnum, "Blocker", 5),
    };

    public static string SeverityEnumName(NativePlatform platform) =>
        platform == NativePlatform.Android ? AndroidSeverityEnum : IosSeverityEnum;

    /// <summary>The native value of a member, or null when the platform has no such member.</summary>
    public static long? Lookup(NativePlatform platform, string enumName, string member)
    {
        foreach (var e in Entries)
        {
            if (e.Platform == platform && e.EnumName == enumName && e.Member == member)
            {
                return e.Value;
            }
        }
        return null;
    }

    /// <summary>The member name for a value, or null when the platform has none.</summary>
    public static string? MemberName(NativePlatform platform, string enumName, long value)
    {
        foreach (var e in Entries)
        {
            if (e.Platform == platform && e.EnumName == enumName && e.Value == value)
            {
                return e.Member;
            }
        }
        return null;
    }

    public static IReadOnlyList<long> Values(NativePlatform platform, string enumName) =>
        Entries.Where(e => e.Platform == platform && e.EnumName == enumName).Select(e => e.Value).OrderBy(v => v).ToArray();
}
