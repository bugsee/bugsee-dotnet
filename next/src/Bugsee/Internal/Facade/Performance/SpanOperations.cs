using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Safety;

namespace BugseePlugin.Internal.Facade.Performance
{
    /// <summary>
    /// The managed core of the spans area. Starting never returns <c>null</c> and never throws: a span that cannot be started is a
    /// <see cref="NoopSpan"/>; a native start that fails or declines leaves a managed-only span (no native handle) that still tracks
    /// its own state. A started transaction or span becomes the active span of the current async flow (<see cref="SpanContext"/>).
    /// </summary>
    internal static class SpanOperations
    {
        public static IBugseeTransaction StartTransaction(FacadeRuntime rt, string? name, string? operation, IReadOnlyDictionary<string, object>? attributes)
        {
            if (string.IsNullOrEmpty(name))
            {
                Guard.InvalidArgument("name", "StartTransaction");
                return NoopSpan.Instance;
            }
            if (string.IsNullOrEmpty(operation))
            {
                Guard.InvalidArgument("operation", "StartTransaction");
                return NoopSpan.Instance;
            }

            if (rt.Recording.Refuse()) return NoopSpan.Instance; // after a user stop nothing is recorded

            var cleanName = SurrogateSanitizer.Sanitize(name)!;
            var cleanOperation = SurrogateSanitizer.Sanitize(operation)!;
            var copy = CopyAttributes(attributes);
            var native = rt.Performance;
            var session = Guard.Run(() => native.Session, 0L, "StartTransaction");
            var handle = Guard.Run<object?>(() => native.StartTransaction(cleanName, cleanOperation, copy), null, "StartTransaction");
            rt.NoteDropped("StartTransaction");

            var transaction = new ManagedTransaction(native, session, handle, cleanName, cleanOperation);
            SpanContext.Set(transaction);
            return transaction;
        }

        public static IBugseeSpan StartSpan(FacadeRuntime rt, string? operation, string? description)
        {
            if (string.IsNullOrEmpty(operation))
            {
                Guard.InvalidArgument("operation", "StartSpan");
                return NoopSpan.Instance;
            }

            if (rt.Recording.Refuse()) return NoopSpan.Instance;

            var span = SpanContext.Active()?.TryStartChild(operation, description) ?? StartRoot(rt, operation, description);
            SpanContext.Set(span);
            return span;
        }

        public static IBugseeSpan? GetActiveSpan(FacadeRuntime rt) => SpanContext.Active();

        private static ManagedSpan StartRoot(FacadeRuntime rt, string operation, string? description)
        {
            var op = SurrogateSanitizer.Sanitize(operation)!;
            var desc = SurrogateSanitizer.Sanitize(description);
            var native = rt.Performance;
            var session = Guard.Run(() => native.Session, 0L, "StartSpan");
            var handle = Guard.Run<object?>(() => native.StartSpan(op, desc), null, "StartSpan");
            rt.NoteDropped("StartSpan");
            return new ManagedSpan(native, session, handle, op, desc, null, null);
        }

        /// <summary>A copy holding only the valid entries; one warning (parameter name only) when any was dropped.</summary>
        private static IReadOnlyDictionary<string, object>? CopyAttributes(IReadOnlyDictionary<string, object>? source)
        {
            if (source == null)
            {
                return null;
            }

            var copy = new Dictionary<string, object>(StringComparer.Ordinal);
            var dropped = false;
            foreach (var pair in source)
            {
                if (!AttributeValidator.Validate(pair.Key, pair.Value).IsValid)
                {
                    dropped = true;
                    continue;
                }
                copy[SurrogateSanitizer.Sanitize(pair.Key)!] = pair.Value is string text ? SurrogateSanitizer.Sanitize(text)! : pair.Value;
            }
            if (dropped)
            {
                Guard.InvalidArgument("attributes", "StartTransaction");
            }
            return copy;
        }
    }
}
