using System.Collections.Generic;

namespace BugseePlugin.Internal.Facade.Performance
{
    /// <summary>How a <see cref="BugseeSpanStatus"/> crosses to each platform. STUB (red commit).</summary>
    internal static class SpanStatusTable
    {
        public static IReadOnlyList<BugseeSpanStatus> All { get; } = new BugseeSpanStatus[0];

        public static string? AndroidName(BugseeSpanStatus status) => null;

        public static int? IosValue(BugseeSpanStatus status) => null;
    }
}
