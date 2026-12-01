using System;
using System.Threading;
using BugseePlugin.Internal.Channel;

namespace BugseePlugin.Internal.Facade.Capture
{
    /// <summary>
    /// A native log entry as the platform file exposes it: plain strings, no binding types. Names are the SDKs' own enum
    /// member names, which the managed enums spell identically (Error, Warning, Info, Debug, Verbose; Unknown, StdOut, StdErr,
    /// WebView, Custom). <see cref="SourceName"/> is null where the SDK has no such member (iOS).
    /// </summary>
    internal interface INativeLogEntry
    {
        string? Tag { get; }
        string? Text { get; }
        string? LevelName { get; }
        string? SourceName { get; }

        /// <summary>Writes the filter's answer back to the native entry. <paramref name="levelName"/> null leaves the level alone.</summary>
        void Write(string? text, string? levelName);
    }

    /// <summary>
    /// The host-testable half of the native log filter (rows D1, D8). The platform file wraps the native entry and says what
    /// "keep" and "drop" mean there (Android: call the SDK callback, or do not; iOS: the decision block with the entry, or with
    /// nil). Everything else, the classification, the write-back, the exactly-once and fail-closed rules, is here.
    /// Never throws: anything that goes wrong drops the line (a filter that cannot answer must not let the original through).
    /// </summary>
    internal static class NativeLogGlue
    {
        public static void Run(INativeLogEntry entry, NativeLogFilter filter, Action keep, Action drop)
        {
            var done = 0;

            void Finish(bool keepIt)
            {
                if (Interlocked.Exchange(ref done, 1) != 0) return;
                Swallow(keepIt ? keep : drop);
            }

            try
            {
                var source = ParseSource(entry.SourceName);
                var line = new LogEvent(entry.Tag, entry.Text, ParseLevel(entry.LevelName), source, -1);
                var isProtected = source == LogSource.Custom || source == LogSource.WebView;
                filter(line, isProtected, SubmitScope.IsActive, result =>
                {
                    if (result == null)
                    {
                        Finish(false);
                        return;
                    }
                    bool written;
                    try
                    {
                        if (Volatile.Read(ref done) != 0) return;
                        entry.Write(result.Text, result.Level?.ToString());
                        written = true;
                    }
                    catch (Exception)
                    {
                        written = false;
                    }
                    Finish(written);
                });
            }
            catch (Exception)
            {
                Finish(false);
            }
        }

        private static LogSource ParseSource(string? name)
            => Enum.TryParse(name, false, out LogSource source) && Enum.IsDefined(typeof(LogSource), source) ? source : LogSource.Unknown;

        private static LogLevel? ParseLevel(string? name)
            => Enum.TryParse(name, false, out LogLevel level) && Enum.IsDefined(typeof(LogLevel), level) ? level : (LogLevel?)null;

        private static void Swallow(Action action)
        {
            try
            {
                action();
            }
            catch (Exception)
            {
            }
        }
    }
}
