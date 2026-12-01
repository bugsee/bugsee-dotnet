using System.Collections.Generic;

namespace BugseePlugin.Internal.Facade.Performance
{
    /// <summary>
    /// PHASE (b) SEAM. What the spans area needs from the native SDK (Android <c>Bugsee.startTransaction/startSpan</c> and
    /// <c>Span</c>; iOS <c>startTransactionWithName:</c>, <c>startSpanWithOperation:</c>, <c>BGSSpan</c>), in managed types. A span is an
    /// opaque handle the implementation chooses (the native object); the facade never looks inside. A <c>null</c> handle
    /// means "no native span" and the facade then keeps a managed-only span. The native "active span" is per thread
    /// and the facade runs on <c>await</c> hops, so the facade never asks native for it (see docs/facade/p3-data.md): the managed
    /// active span is an <c>AsyncLocal</c> and parents are passed explicitly through <see cref="StartChild"/>.
    /// Plain net8.0 uses <see cref="NeutralPerformance"/>.
    /// </summary>
    internal interface INativePerformance
    {
        /// <summary>Changes whenever the SDK session changes (stop, relaunch); a handle of an older session is dead and is never passed back.</summary>
        long Session { get; }

        object? StartTransaction(string name, string operation, IReadOnlyDictionary<string, object>? attributes);

        /// <summary>A span without an explicit parent (native decides, normally a root span).</summary>
        object? StartSpan(string operation, string? description);

        object? StartChild(object parent, string operation, string? description);

        void SetName(object span, string name);

        void SetDescription(object span, string? description);

        void SetAttribute(object span, string key, object value);

        /// <summary>The status crosses by the platform's own value: Android by constant name, iOS by integer, both from <see cref="SpanStatusTable"/>.</summary>
        void SetStatus(object span, BugseeSpanStatus status);

        void Finish(object span, BugseeSpanStatus? status);
    }
}
