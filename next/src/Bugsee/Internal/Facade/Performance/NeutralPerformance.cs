using System.Collections.Generic;

namespace BugseePlugin.Internal.Facade.Performance
{
    /// <summary>
    /// Plain net8.0 (no native SDK): no native span exists. Every start returns <c>null</c>, so the facade keeps managed-only
    /// spans that track their own state (finished, active, children) and record nothing.
    /// </summary>
    internal sealed class NeutralPerformance : INativePerformance
    {
        public long Session => 0;

        public object? StartTransaction(string name, string operation, IReadOnlyDictionary<string, object>? attributes) => null;

        public object? StartSpan(string operation, string? description) => null;

        public object? StartChild(object parent, string operation, string? description) => null;

        public void SetName(object span, string name)
        {
        }

        public void SetDescription(object span, string? description)
        {
        }

        public void SetAttribute(object span, string key, object value)
        {
        }

        public void SetStatus(object span, BugseeSpanStatus status)
        {
        }

        public void Finish(object span, BugseeSpanStatus? status)
        {
        }
    }
}
