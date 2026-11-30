using System.Collections.Generic;
using BugseePlugin.Internal.Facade.Core;

namespace BugseePlugin.Internal.Facade.Performance
{
    /// <summary>The managed core of the spans area. STUB (red commit): hands out no-op spans.</summary>
    internal static class SpanOperations
    {
        public static IBugseeTransaction StartTransaction(FacadeRuntime rt, string? name, string? operation, IReadOnlyDictionary<string, object>? attributes) => NoopSpan.Instance;

        public static IBugseeSpan StartSpan(FacadeRuntime rt, string? operation, string? description) => NoopSpan.Instance;

        public static IBugseeSpan? GetActiveSpan(FacadeRuntime rt) => null;
    }
}
