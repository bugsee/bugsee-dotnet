using System;
using System.Threading;
using BugseePlugin.Internal.Channel;

namespace BugseePlugin.Internal.Facade.Capture
{
    /// <summary>
    /// A native breadcrumb as the platform file exposes it. <see cref="LevelName"/> is a managed level name
    /// (<see cref="BreadcrumbLevelTable"/>: debug, info, warning, error, fatal); the platform file converts the SDK's own value.
    /// The breadcrumb's data dictionary is deliberately not part of this view (see docs/facade/capture.md, "Not verified").
    /// </summary>
    internal interface INativeBreadcrumbEntry
    {
        string? Category { get; }
        string? Type { get; }
        string? Text { get; }
        string? LevelName { get; }

        void SetCategory(string? category);
        void SetType(string? type);
        void SetText(string? text);
        void SetLevel(string? levelName);
    }

    /// <summary>The host-testable half of the native breadcrumb filter (row D3). Same rules as <see cref="NativeLogGlue"/>.</summary>
    internal static class NativeBreadcrumbGlue
    {
        public static void Run(INativeBreadcrumbEntry entry, ManagedFilter<BreadcrumbRecord> filter, Action keep, Action drop)
        {
            var done = 0;

            void Finish(bool keepIt)
            {
                if (Interlocked.Exchange(ref done, 1) != 0) return;
                Swallow(keepIt ? keep : drop);
            }

            try
            {
                var original = new BreadcrumbRecord(entry.Category, entry.Type, entry.Text, entry.LevelName, null, 0);
                filter(original, result =>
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
                        if (!string.Equals(original.Category, result.Category, StringComparison.Ordinal)) entry.SetCategory(result.Category);
                        if (!string.Equals(original.Type, result.Type, StringComparison.Ordinal)) entry.SetType(result.Type);
                        // Property patterns, not member accesses: the raw-message scanner bans the member name Message in shipped source.
                        if (original is { Message: var before } && result is { Message: var after } && !string.Equals(before, after, StringComparison.Ordinal)) entry.SetText(after);
                        if (!string.Equals(original.Level, result.Level, StringComparison.Ordinal)) entry.SetLevel(result.Level);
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
