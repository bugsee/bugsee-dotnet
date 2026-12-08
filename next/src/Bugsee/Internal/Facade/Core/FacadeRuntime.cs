using System;
using System.Threading;
using BugseePlugin.Internal.Lifecycle;
using BugseePlugin.Internal.Safety;

namespace BugseePlugin.Internal.Facade.Core
{
    /// <summary>
    /// The composition root of the facade: the one object that owns the seams to the native side. It is partial; each
    /// module adds <c>FacadeRuntime.&lt;Area&gt;.cs</c> with its own seam property, and each platform adds
    /// <c>Platforms/&lt;P&gt;/Facade/&lt;Area&gt;/FacadeRuntime.&lt;Area&gt;.&lt;P&gt;.cs</c> implementing the area's
    /// <c>partial void Create...</c> factory. A factory nobody implements (plain net8.0) leaves the seam null and the
    /// area falls back to its neutral implementation. See docs/facade/design-rules.md, "Seams".
    /// </summary>
    internal sealed partial class FacadeRuntime
    {
        private static readonly AsyncLocal<FacadeRuntime?> Overridden = new AsyncLocal<FacadeRuntime?>();
        // One gate for the stateful lazy parts (feedback, view hierarchy, exceptions, reports, appearance): they are created exactly
        // once, so a registration made on a first caller's instance is never lost to a racing one. Reentrant: a part may read another.
        private readonly object _lazyGate = new object();

        private T Lazy<T>(ref T? field, Func<T> create) where T : class
        {
            var current = Volatile.Read(ref field);
            if (current != null) return current;
            lock (_lazyGate)
            {
                return field ??= create();
            }
        }

        private static readonly Lazy<FacadeRuntime> ProcessWide = new Lazy<FacadeRuntime>(() => new FacadeRuntime());

        /// <summary>Production: seams come from the platform factories compiled into this build.</summary>
        public FacadeRuntime()
        {
            INativeCore? core = null;
            CreateNativeCore(ref core);
            Core = core ?? NeutralNativeCore.Instance;
        }

        /// <summary>Tests: seams are given.</summary>
        public FacadeRuntime(INativeCore core)
        {
            Core = core;
        }

        /// <summary>The runtime every public member uses: the test override for this async flow, else the process-wide one.</summary>
        public static FacadeRuntime Current => Overridden.Value ?? ProcessWide.Value;

        public INativeCore Core { get; }

        /// <summary>
        /// The "discarding after a user stop" window shared by every area (events, logs, attributes, spans, exceptions,
        /// reports, the channel queue). The lifecycle controller opens and closes it; producers ask it.
        /// </summary>
        public ProductionGate Recording { get; } = new ProductionGate();

        /// <summary>The native SDK behind this build, or null on plain net8.0.</summary>
        public NativePlatform? Platform => Core.Platform;

        public bool IsSupported => Platform != null;

        /// <summary>Test seam: makes <paramref name="runtime"/> current for this async flow until the scope is disposed.</summary>
        public static IDisposable Override(FacadeRuntime runtime)
        {
            var previous = Overridden.Value;
            Overridden.Value = runtime;
            return new OverrideScope(previous);
        }

        /// <summary>
        /// Called by a member that has nothing to forward to on plain net8.0 (design rule 9): one debug warning per
        /// process, naming the member. Silent where a native SDK exists.
        /// </summary>
        public void NoteDropped(string member)
        {
            if (!IsSupported)
            {
                FacadeDiagnostics.WarnOnce(
                    "neutral-platform",
                    member + ": there is no native Bugsee SDK in this build (plain net8.0), so Bugsee calls are dropped. "
                    + "Bugsee.IsSupported is false here.");
            }
        }

        partial void CreateNativeCore(ref INativeCore? core);

        private sealed class OverrideScope : IDisposable
        {
            private readonly FacadeRuntime? _previous;

            public OverrideScope(FacadeRuntime? previous) => _previous = previous;

            public void Dispose() => Overridden.Value = _previous;
        }
    }
}
