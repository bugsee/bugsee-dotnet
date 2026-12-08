using System;
using System.Collections.Generic;
using BugseePlugin.Bindings.iOS;
using BugseePlugin.Internal.Facade.Performance;
using BugseePlugin.Internal.Safety;
using Foundation;

namespace BugseePlugin.Platforms.Ios.Facade
{
    /// <summary>
    /// iOS implementation of <see cref="INativePerformance"/>. The handle is the SDK's <c>BGSSpan</c> object. The native "active span"
    /// is never used (it is per thread); parents are passed explicitly. The session changes when the SDK reports Stopped
    /// (<see cref="SpanSessionTracker"/>, fed by the iOS adapter's lifecycle dispatcher, which starts the adapter). Conversions only. Not verified on a device.
    /// </summary>
    internal sealed class IosNativePerformance : INativePerformance
    {
        private readonly SpanSessionTracker _session = new SpanSessionTracker();

        public IosNativePerformance()
        {
            IosPlatformHost.EnsureStarted().Lifecycle.Subscribe(_session.OnLifecycle);
        }

        public long Session => _session.Current;

        public object? StartTransaction(string name, string operation, IReadOnlyDictionary<string, object>? attributes)
        {
            if (attributes == null) return BugseeNative.StartTransaction(name, operation);
            var map = new Dictionary<string, object?>(attributes.Count, StringComparer.Ordinal);
            foreach (var pair in attributes) map[pair.Key] = pair.Value;
            return BugseeNative.StartTransaction(name, operation, IosFacadeValues.ToDictionary(map));
        }

        public object? StartSpan(string operation, string? description) => BugseeNative.StartSpan(operation, description);

        public object? StartChild(object parent, string operation, string? description) => Span(parent).StartChildSpan(operation, description);

        public void SetName(object span, string name) => Span(span).SetName(name);

        public void SetDescription(object span, string? description) => Span(span).SetDescription(description);

        public void SetAttribute(object span, string key, object value) => Span(span).SetAttribute(key, IosFacadeValues.ToNS(value));

        public void SetStatus(object span, BugseeSpanStatus status) => Span(span).SetStatus(Status(status));

        public void Finish(object span, BugseeSpanStatus? status)
        {
            if (status.HasValue)
            {
                Span(span).Finish(Status(status.Value));
            }
            else
            {
                Span(span).Finish();
            }
        }

        private static IBGSSpan Span(object handle) => (IBGSSpan)handle;

        private static BGSSpanStatus Status(BugseeSpanStatus status)
        {
            var value = SpanStatusTable.IosValue(status) ?? throw new InvalidOperationException(SafeError.Describe("iOS span status"));
            return (BGSSpanStatus)value;
        }
    }
}
