using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Safety;

namespace BugseePlugin.Internal.Facade.Appearance
{
    internal enum AppearanceArea
    {
        Report = 0,
        Feedback = 1,
    }

    internal enum AppearanceValueKind
    {
        Color = 0,
        Text = 1,
    }

    /// <summary>
    /// One appearance name and what it is called natively. Android keys and iOS property names are extracted from the pinned SDKs
    /// (tests/Bugsee.Tests/Facade/Appearance/Fixtures); <see cref="IosApplied"/> is false for a property the iOS header marks
    /// "Not applied" (accepted by the SDK, not used).
    /// </summary>
    internal sealed record AppearanceEntry(AppearanceArea Area, string Name, AppearanceValueKind Kind, string? AndroidKey, string? IosKey, bool IosApplied)
    {
        /// <summary>The native key for <paramref name="platform"/>, or null when that platform has no such name (or does not apply it).</summary>
        public string? KeyFor(NativePlatform? platform) => platform switch
        {
            NativePlatform.Android => AndroidKey,
            NativePlatform.Ios => IosApplied ? IosKey : null,
            _ => null,
        };
    }

    internal static class AppearanceTable
    {
        public static IReadOnlyList<AppearanceEntry> Entries { get; } = new AppearanceEntry[]
        {

        };

        public static AppearanceEntry? Find(AppearanceArea area, string name)
        {
            foreach (var e in Entries)
            {
                if (e.Area == area && string.Equals(e.Name, name, StringComparison.Ordinal))
                {
                    return e;
                }
            }
            return null;
        }
    }
}
