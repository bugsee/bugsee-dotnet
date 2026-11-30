using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;

namespace BugseePlugin.Internal.Facade.Core
{
    /// <summary>
    /// The one place the facade tells a developer something went wrong without throwing (design rule 3). Output goes to
    /// an attached debugger only, so a shipped app is silent. Callers pass text built from literals, parameter NAMES
    /// and <c>SafeError</c>; never a value and never an exception message (privacy rule).
    /// A <see cref="Capture"/> scope (per async flow, so parallel tests do not see each other) redirects the output
    /// and keeps its own once-per-key state.
    /// </summary>
    internal static class FacadeDiagnostics
    {
        private const string Prefix = "Bugsee: ";

        private static readonly AsyncLocal<CapturedDiagnostics?> Captured = new AsyncLocal<CapturedDiagnostics?>();
        private static readonly ConcurrentDictionary<string, bool> ProcessOnce = new ConcurrentDictionary<string, bool>();

        public static void Warn(string text) => Write(Captured.Value, Prefix + text);

        public static void WarnOnce(string key, string text)
        {
            var scope = Captured.Value;
            var first = scope != null ? scope.FirstTime(key) : ProcessOnce.TryAdd(key, true);
            if (first)
            {
                Write(scope, Prefix + text);
            }
        }

        public static CapturedDiagnostics Capture(bool throwOnWrite = false)
        {
            var scope = new CapturedDiagnostics(Captured.Value, throwOnWrite, previous => Captured.Value = previous);
            Captured.Value = scope;
            return scope;
        }

        private static void Write(CapturedDiagnostics? scope, string line)
        {
            try
            {
                if (scope != null)
                {
                    scope.Add(line);
                }
                else if (Debugger.IsAttached)
                {
                    Debugger.Log(1, "Bugsee", line + "\n");
                }
            }
            catch (Exception)
            {
                // A broken sink must never become the app's problem.
            }
        }
    }

    internal sealed class CapturedDiagnostics : IDisposable
    {
        private readonly object _gate = new object();
        private readonly List<string> _messages = new List<string>();
        private readonly HashSet<string> _once = new HashSet<string>(StringComparer.Ordinal);
        private readonly CapturedDiagnostics? _previous;
        private readonly bool _throwOnWrite;
        private readonly Action<CapturedDiagnostics?> _restore;

        internal CapturedDiagnostics(CapturedDiagnostics? previous, bool throwOnWrite, Action<CapturedDiagnostics?> restore)
        {
            _previous = previous;
            _throwOnWrite = throwOnWrite;
            _restore = restore;
        }

        public IReadOnlyList<string> Messages
        {
            get
            {
                lock (_gate)
                {
                    return _messages.ToArray();
                }
            }
        }

        internal bool FirstTime(string key)
        {
            lock (_gate)
            {
                return _once.Add(key);
            }
        }

        internal void Add(string line)
        {
            if (_throwOnWrite)
            {
                throw new InvalidOperationException("sink failure");
            }
            lock (_gate)
            {
                _messages.Add(line);
            }
        }

        public void Dispose() => _restore(_previous);
    }
}
