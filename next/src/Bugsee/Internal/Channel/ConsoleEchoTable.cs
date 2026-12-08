using System;
using System.Collections.Generic;

namespace BugseePlugin.Internal.Channel
{
    internal enum EchoVerdict
    {
        /// <summary>Not an echo (or a cap fired): run the user's filter on this line as usual.</summary>
        NotAnEcho,

        /// <summary>The native copy of a line the managed layer already forwarded: drop it, before the user's filter.</summary>
        DropAsEcho,
    }

    /// <summary>Limits of <see cref="ConsoleEchoTable"/>. Every cap fails toward a second filter call, never a lost line.</summary>
    internal sealed class EchoCaps
    {
        public int MaxDistinctTexts { get; set; } = 256;
        public int MaxCreditsPerText { get; set; } = 8;
        public int MaxTextLength { get; set; } = 8192;

        /// <summary>A credit older than this is forgotten. The echo arrives right after the forward or not at all.</summary>
        public TimeSpan CreditLifetime { get; set; } = TimeSpan.FromSeconds(5);
    }

    /// <summary>
    /// The one-time console echo drop (workbook 5.5.1 to 5.5.3, 5.6.5), as its own component.
    ///
    /// When the wrapper forwards a managed console line into the channel, a debug build captures the process
    /// log and the SDK sees the same text a second time (logcat, stdout, stderr). The adapter calls
    /// <see cref="NoteForwarded"/> synchronously BEFORE the forward (5.6: a queued note lands after the native
    /// reader has already seen the line), and the native filter asks <see cref="Classify"/> before it runs the
    /// user's callback.
    ///
    /// - A forwarded line earns one credit for its text. The first equal native line consumes it and is dropped as
    ///   the echo (5.5.2); the next equal line is a different line and is not dropped.
    /// - A line the user protected is kept even when the text matches, and is checked BEFORE the equal-text
    ///   drop (5.5.3). It still consumes one credit: it is the likeliest owner of that credit, and leaving the credit
    ///   behind could drop a later genuine line (a lost line), while consuming merely costs a second filter call.
    /// - Caps (5.6.5): text longer than <see cref="EchoCaps.MaxTextLength"/> earns no credit; at most
    ///   <see cref="EchoCaps.MaxCreditsPerText"/> credits per text; at most <see cref="EchoCaps.MaxDistinctTexts"/>
    ///   texts (the oldest is evicted); credits expire after <see cref="EchoCaps.CreditLifetime"/>. Every one of
    ///   these removes or refuses a credit, so a cap can only turn a would-be drop into a normal filter call.
    /// - A single trailing line terminator is ignored when comparing: stdout/stderr add one.
    ///
    /// Thread safety: one short lock, no callbacks inside it.
    /// </summary>
    internal sealed class ConsoleEchoTable
    {
        private sealed class Entry
        {
            public readonly Queue<long> CreditTimes = new Queue<long>();
            public long LastTouched;
        }

        private readonly object _gate = new object();
        private readonly Dictionary<string, Entry> _entries = new Dictionary<string, Entry>(StringComparer.Ordinal);
        private readonly IClock _clock;
        private readonly EchoCaps _caps;

        public ConsoleEchoTable(IClock clock, EchoCaps? caps = null)
        {
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _caps = caps ?? new EchoCaps();
        }

        public int DistinctTextCount
        {
            get { lock (_gate) { return _entries.Count; } }
        }

        public int CreditsFor(string text)
        {
            var key = Normalize(text);
            lock (_gate)
            {
                if (!_entries.TryGetValue(key, out var entry)) return 0;
                Expire(entry, _clock.NowMs);
                return entry.CreditTimes.Count;
            }
        }

        /// <summary>The managed layer is about to forward this text into the channel.</summary>
        public void NoteForwarded(string? text)
        {
            if (text == null) return;
            var key = Normalize(text);
            if (key.Length > _caps.MaxTextLength) return; // cap: no credit -> a second filter call

            var now = _clock.NowMs;
            lock (_gate)
            {
                if (!_entries.TryGetValue(key, out var entry))
                {
                    if (_entries.Count >= _caps.MaxDistinctTexts) EvictOldest();
                    entry = new Entry();
                    _entries.Add(key, entry);
                }
                Expire(entry, now);
                if (entry.CreditTimes.Count < _caps.MaxCreditsPerText) entry.CreditTimes.Enqueue(now);
                entry.LastTouched = now;
            }
        }

        /// <summary>The native filter received a line with this text.</summary>
        public EchoVerdict Classify(string? text, bool isProtected)
        {
            if (text == null) return EchoVerdict.NotAnEcho;
            var key = Normalize(text);
            var now = _clock.NowMs;
            lock (_gate)
            {
                if (!_entries.TryGetValue(key, out var entry)) return EchoVerdict.NotAnEcho;
                Expire(entry, now);
                if (entry.CreditTimes.Count == 0)
                {
                    _entries.Remove(key);
                    return EchoVerdict.NotAnEcho;
                }
                entry.CreditTimes.Dequeue();
                if (entry.CreditTimes.Count == 0) _entries.Remove(key);
                return isProtected ? EchoVerdict.NotAnEcho : EchoVerdict.DropAsEcho;
            }
        }

        /// <summary>Removes a single trailing "\n", "\r\n" or "\r". Exposed for the adapters' own comparisons.</summary>
        public static string Normalize(string text)
        {
            if (text.EndsWith("\r\n", StringComparison.Ordinal)) return text.Substring(0, text.Length - 2);
            if (text.EndsWith("\n", StringComparison.Ordinal) || text.EndsWith("\r", StringComparison.Ordinal))
                return text.Substring(0, text.Length - 1);
            return text;
        }

        private void Expire(Entry entry, long now)
        {
            var lifetime = (long)_caps.CreditLifetime.TotalMilliseconds;
            while (entry.CreditTimes.Count > 0 && now - entry.CreditTimes.Peek() >= lifetime)
            {
                entry.CreditTimes.Dequeue();
            }
        }

        private void EvictOldest()
        {
            string? oldestKey = null;
            var oldest = long.MaxValue;
            foreach (var pair in _entries)
            {
                if (pair.Value.LastTouched < oldest)
                {
                    oldest = pair.Value.LastTouched;
                    oldestKey = pair.Key;
                }
            }
            if (oldestKey != null) _entries.Remove(oldestKey);
        }
    }
}
