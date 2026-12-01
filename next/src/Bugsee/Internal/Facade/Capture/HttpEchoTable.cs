using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Channel;

namespace BugseePlugin.Internal.Facade.Capture
{
    /// <summary>
    /// Tells the SDK's own copy of an HttpClient exchange from every other native network event (V finding network.dead-port-once).
    /// On Android the handler under <c>HttpClient</c> is <c>AndroidMessageHandler</c>, which uses <c>URLConnection</c>, so the SDK
    /// records the same exchange a second time. The wrapper notes each exchange it records (its event ids, and one credit per
    /// method and URL at the Before stage, noted BEFORE the submit and so before the request can start); the first native Before
    /// with the same method and URL consumes the credit, and that native event id is dropped at every stage. Wrapper event ids are
    /// never dropped. The method and URL are compared in the canonical form of <see cref="Canonical"/> (the native URL has been through the
    /// SDK's default sanitizer, the wrapper's has not). Credits expire, so a copy that never comes does not drop a later, genuine request. Bounded; one short lock.
    /// </summary>
    internal sealed class HttpEchoTable
    {
        private const int MaxEntries = 512;
        private static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(30);

        private readonly object _gate = new object();
        private readonly IClock _clock;
        private readonly HashSet<string> _wrapperIds = new HashSet<string>(StringComparer.Ordinal);
        private readonly Queue<string> _wrapperOrder = new Queue<string>();
        private readonly Dictionary<string, Queue<long>> _credits = new Dictionary<string, Queue<long>>(StringComparer.Ordinal);
        private readonly HashSet<string> _echoIds = new HashSet<string>(StringComparer.Ordinal);
        private readonly Queue<string> _echoOrder = new Queue<string>();

        public HttpEchoTable(IClock clock)
        {
            _clock = clock;
        }

        /// <summary>The wrapper is about to submit an event of its own exchange. At the Before stage it also earns one credit.</summary>
        public void NoteWrapperEvent(string id, string? method, string? url, bool before)
        {
            lock (_gate)
            {
                if (_wrapperIds.Add(id))
                {
                    _wrapperOrder.Enqueue(id);
                    while (_wrapperOrder.Count > MaxEntries) _wrapperIds.Remove(_wrapperOrder.Dequeue());
                }
                if (!before) return;
                var key = Key(method, url);
                if (!_credits.TryGetValue(key, out var times))
                {
                    if (_credits.Count >= MaxEntries) _credits.Clear();
                    _credits[key] = times = new Queue<long>();
                }
                times.Enqueue(_clock.NowMs);
            }
        }

        /// <summary>True when this native event is the SDK's second copy of an exchange the wrapper already records.</summary>
        public bool IsEcho(string id, string? method, string? url, string? stage)
        {
            lock (_gate)
            {
                if (_wrapperIds.Contains(id)) return false;
                if (_echoIds.Contains(id)) return true;
                if (!string.Equals(stage, "Before", StringComparison.OrdinalIgnoreCase)) return false;
                var key = Key(method, url);
                if (!_credits.TryGetValue(key, out var times)) return false;
                var now = _clock.NowMs;
                while (times.Count > 0 && now - times.Peek() >= (long)Lifetime.TotalMilliseconds) times.Dequeue();
                if (times.Count == 0)
                {
                    _credits.Remove(key);
                    return false;
                }
                times.Dequeue();
                if (times.Count == 0) _credits.Remove(key);
                _echoIds.Add(id);
                _echoOrder.Enqueue(id);
                while (_echoOrder.Count > MaxEntries) _echoIds.Remove(_echoOrder.Dequeue());
                return true;
            }
        }

        private static string Key(string? method, string? url) => (method ?? string.Empty).ToUpperInvariant() + " " + Canonical(url);

        /// <summary>
        /// One form for both sides. The wrapper notes the URL as the app wrote it; the native side compares the URL AFTER the SDK's default
        /// sanitizer (userinfo stripped, secret query values rewritten) and with escapes as sent. So only what neither side rewrites is kept:
        /// scheme, host, port and the escaped path. The query, the userinfo and the fragment are left out. Not a URL: compared verbatim.
        /// </summary>
        internal static string Canonical(string? url)
        {
            if (string.IsNullOrEmpty(url)) return string.Empty;
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.IsFile || string.IsNullOrEmpty(uri.Host)) return url!;
            return uri.Scheme + "://" + uri.Host + ":" + uri.Port.ToString(System.Globalization.CultureInfo.InvariantCulture) + uri.AbsolutePath;
        }
    }
}
