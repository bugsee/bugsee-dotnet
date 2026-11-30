using System;
using System.Collections.Generic;

namespace BugseePlugin.Internal.Lifecycle
{
    /// <summary>
    /// Turns the native <c>onLifecycleEvent(name, data)</c> into managed events (workbook Part 4).
    /// Thread: native delivers off the main thread, one event at a time; subscribers run on that
    /// thread and must not block. A throwing subscriber never reaches native and never stops
    /// the other subscribers; nothing about the exception is kept (workbook 1.6).
    /// </summary>
    internal sealed class LifecycleDispatcher
    {
        private readonly object _gate = new object();
        private Action<LifecycleEvent>[] _subscribers = new Action<LifecycleEvent>[0];

        /// <summary>
        /// Called with the event after it was classified, before subscribers run. The channel holder
        /// is wired here so the status is current by the time anyone reacts to the event.
        /// </summary>
        public Action<LifecycleEvent>? Observer { get; set; }

        public void Subscribe(Action<LifecycleEvent> subscriber)
        {
            if (subscriber == null) throw new ArgumentNullException(nameof(subscriber));
            lock (_gate)
            {
                var next = new Action<LifecycleEvent>[_subscribers.Length + 1];
                Array.Copy(_subscribers, next, _subscribers.Length);
                next[next.Length - 1] = subscriber;
                _subscribers = next;
            }
        }

        /// <summary>Pure classification (4.2, 4.3, 4.5, 4.6). No side effects.</summary>
        public static LifecycleEvent Classify(string? nativeName, object? data)
        {
            var raw = nativeName ?? string.Empty;
            // Strip the prefix exactly once (4.2). A name without it is forwarded as it came.
            var name = raw.StartsWith(LifecycleEventNames.Prefix, StringComparison.Ordinal)
                ? raw.Substring(LifecycleEventNames.Prefix.Length)
                : raw;

            var known = IndexOf(LifecycleEventNames.All, name) >= 0;
            SdkStatus? status = null;
            switch (name)
            {
                case LifecycleEventNames.Launching: status = SdkStatus.Launching; break;
                case LifecycleEventNames.Launched: status = SdkStatus.Launched; break;
                case LifecycleEventNames.Stopping: status = SdkStatus.Stopping; break;
                case LifecycleEventNames.Stopped: status = SdkStatus.Stopped; break;
            }

            string? reportId = null;
            if (IndexOf(LifecycleEventNames.ReportIdCarrying, name) >= 0
                && data is string s && s.Length > 0)
            {
                reportId = s;
            }

            return new LifecycleEvent(name, known, status, reportId, data);
        }

        /// <summary>The entry point the platform adapter calls from the native callback.</summary>
        public LifecycleEvent OnLifecycleEvent(string? nativeName, object? data)
        {
            var evt = Classify(nativeName, data);
            Run(Observer, evt);
            Action<LifecycleEvent>[] snapshot;
            lock (_gate) { snapshot = _subscribers; }
            foreach (var subscriber in snapshot)
            {
                Run(subscriber, evt);
            }
            return evt;
        }

        private static void Run(Action<LifecycleEvent>? target, LifecycleEvent evt)
        {
            if (target == null) return;
            try { target(evt); }
            catch (Exception) { /* swallow: no message, no stack, nothing from the event goes anywhere */ }
        }

        private static int IndexOf(IReadOnlyList<string> list, string value)
        {
            for (var i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i], value, StringComparison.Ordinal)) return i;
            }
            return -1;
        }
    }
}
