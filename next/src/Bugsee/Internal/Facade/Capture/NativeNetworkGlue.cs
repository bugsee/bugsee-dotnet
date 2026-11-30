using System;
using System.Collections.Generic;
using System.Threading;
using BugseePlugin.Internal.Channel;

namespace BugseePlugin.Internal.Facade.Capture
{
    /// <summary>
    /// A native network event as the platform file exposes it: plain values, no binding types. <see cref="StageName"/> is a
    /// managed stage name (Before, Complete, Cancel, Error) and <see cref="NoBodyReasonName"/> a name of
    /// <c>BugseeNetworkEventNoBodyReason</c>; the platform file maps the SDK's own spelling to these.
    /// </summary>
    internal interface INativeNetworkEntry
    {
        string Id { get; }
        string? Method { get; }
        string? Url { get; }
        string? StageName { get; }
        int ResponseCode { get; }
        string? StatusText { get; }
        IReadOnlyDictionary<string, string>? Headers { get; }
        string? Body { get; }
        long Size { get; }
        string? ShortError { get; }
        string? NoBodyReasonName { get; }

        void SetUrl(string? url);
        void SetHeaders(IReadOnlyDictionary<string, string>? headers);
        void SetBody(string? body);
        void SetShortError(string? error);
        void SetNoBodyReason(string? reasonName);
    }

    /// <summary>
    /// The host-testable half of the native network filter (row D2). The platform file says what "keep" and "drop" mean
    /// natively. The <c>sanitize</c> argument of <c>Run</c> runs FIRST and is the SDK's built-in redaction where a user filter would otherwise
    /// switch it off (iOS <c>defaultNetworkSanitizer</c>); null where the SDK keeps it anyway (Android). A sanitizer that fails
    /// drops the event: the user's filter must never see, and the SDK never record, an event the built-in redaction did not
    /// get to. Only fields the filter changed are written back. Never throws; any failure drops (fail closed).
    /// </summary>
    internal static class NativeNetworkGlue
    {
        public static void Run(INativeNetworkEntry entry, ManagedFilter<NetworkEventRecord> filter, Action? sanitize, Action keep, Action drop)
        {
            var done = 0;

            void Finish(bool keepIt)
            {
                if (Interlocked.Exchange(ref done, 1) != 0) return;
                Swallow(keepIt ? keep : drop);
            }

            try
            {
                sanitize?.Invoke();
                var original = Read(entry);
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
                        WriteBack(entry, original, result);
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

        private static NetworkEventRecord Read(INativeNetworkEntry e)
            => new NetworkEventRecord(
                e.Id, e.Method, e.Url, e.StageName, e.ResponseCode, e.StatusText, Copy(e.Headers), e.Body, e.Size, e.ShortError, e.NoBodyReasonName);

        private static void WriteBack(INativeNetworkEntry entry, NetworkEventRecord before, NetworkEventRecord after)
        {
            if (!string.Equals(before.Url, after.Url, StringComparison.Ordinal)) entry.SetUrl(after.Url);
            if (!SameHeaders(before.Headers, after.Headers)) entry.SetHeaders(after.Headers);
            if (!string.Equals(before.Body, after.Body, StringComparison.Ordinal)) entry.SetBody(after.Body);
            if (!string.Equals(before.ShortError, after.ShortError, StringComparison.Ordinal)) entry.SetShortError(after.ShortError);
            if (!string.Equals(before.NoBodyReason, after.NoBodyReason, StringComparison.Ordinal)) entry.SetNoBodyReason(after.NoBodyReason);
        }

        private static IReadOnlyDictionary<string, string>? Copy(IReadOnlyDictionary<string, string>? headers)
        {
            if (headers == null) return null;
            var copy = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var pair in headers) copy[pair.Key] = pair.Value;
            return copy;
        }

        private static bool SameHeaders(IReadOnlyDictionary<string, string>? a, IReadOnlyDictionary<string, string>? b)
        {
            if (a == null || b == null) return a == null && b == null;
            if (a.Count != b.Count) return false;
            foreach (var pair in a)
            {
                if (!b.TryGetValue(pair.Key, out var value) || !string.Equals(value, pair.Value, StringComparison.Ordinal)) return false;
            }
            return true;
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
