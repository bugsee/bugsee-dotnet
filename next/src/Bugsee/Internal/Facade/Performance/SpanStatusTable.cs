using System;
using System.Collections.Generic;

namespace BugseePlugin.Internal.Facade.Performance
{
    /// <summary>
    /// How a <see cref="BugseeSpanStatus"/> crosses to each platform (design rule 7: by the platform's own value, never by
    /// position in the managed enum). Android's <c>SpanStatus</c> is an enum crossed by constant name; iOS's
    /// <c>BGSSpanStatus</c> is an NSInteger. Both lists are pinned against files shipped with the SDKs by <c>SpanStatusTableTests</c>.
    /// </summary>
    internal static class SpanStatusTable
    {
        public static IReadOnlyList<BugseeSpanStatus> All { get; } = (BugseeSpanStatus[])Enum.GetValues(typeof(BugseeSpanStatus));

        public static string? AndroidName(BugseeSpanStatus status) => status switch
        {
            BugseeSpanStatus.Ok => "OK",
            BugseeSpanStatus.Error => "ERROR",
            BugseeSpanStatus.Timeout => "TIMEOUT",
            BugseeSpanStatus.Cancelled => "CANCELLED",
            BugseeSpanStatus.DeadlineExceeded => "DEADLINE_EXCEEDED",
            BugseeSpanStatus.Unknown => "UNKNOWN",
            _ => null,
        };

        public static int? IosValue(BugseeSpanStatus status) => status switch
        {
            BugseeSpanStatus.Ok => 0,
            BugseeSpanStatus.Error => 1,
            BugseeSpanStatus.Timeout => 2,
            BugseeSpanStatus.Cancelled => 3,
            BugseeSpanStatus.DeadlineExceeded => 4,
            BugseeSpanStatus.Unknown => 5,
            _ => null,
        };
    }
}
