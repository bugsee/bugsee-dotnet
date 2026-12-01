using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Facade.Data;
using BugseePlugin.Internal.Facade.Performance;
using BugseePlugin.Internal.Safety;
using Perf = global::Com.Bugsee.Library.Contracts.Performance;
using Native = global::Com.Bugsee.Library;

namespace BugseePlugin.Platforms.Droid.Facade
{
    /// <summary>
    /// Android implementation of <see cref="INativePerformance"/>. The handle is the SDK's <c>Span</c> object. The native "active span"
    /// is never used (it is per thread); parents are passed explicitly. The session changes when the SDK reports Stopped
    /// (<see cref="SpanSessionTracker"/>). Conversions only. Not verified on a device.
    /// </summary>
    internal sealed class AndroidNativePerformance : INativePerformance
    {
        private readonly SpanSessionTracker _session = new SpanSessionTracker();

        public AndroidNativePerformance()
        {
            AndroidPlatformHost.Instance.Lifecycle.Subscribe(_session.OnLifecycle);
        }

        public long Session => _session.Current;

        public object? StartTransaction(string name, string operation, IReadOnlyDictionary<string, object>? attributes)
        {
            if (attributes == null) return Native.Bugsee.StartTransaction(name, operation);
            var map = new Dictionary<string, Java.Lang.Object>(StringComparer.Ordinal);
            foreach (var pair in attributes)
            {
                var value = AndroidJavaValues.ToJava(pair.Value);
                if (value != null) map[pair.Key] = value;
            }
            return Native.Bugsee.StartTransaction(name, operation, map);
        }

        public object? StartSpan(string operation, string? description) => Native.Bugsee.StartSpan(operation, description);

        public object? StartChild(object parent, string operation, string? description) => Span(parent).StartChildSpan(operation, description);

        public void SetName(object span, string name) => Span(span).SetName(name);

        public void SetDescription(object span, string? description) => Span(span).SetDescription(description);

        public void SetAttribute(object span, string key, object value) => Span(span).SetAttribute(key, AndroidJavaValues.ToJava(value));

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

        private static Perf.ISpan Span(object handle) => (Perf.ISpan)handle;

        private static Perf.SpanStatus Status(BugseeSpanStatus status)
        {
            var name = SpanStatusTable.AndroidName(status) ?? throw new InvalidOperationException(SafeError.Describe("Android span status"));
            return Perf.SpanStatus.ValueOf(name) ?? throw new InvalidOperationException(SafeError.Describe("Android span status"));
        }
    }
}
