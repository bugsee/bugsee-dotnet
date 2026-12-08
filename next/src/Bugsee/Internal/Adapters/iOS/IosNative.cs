using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Channel;
using BugseePlugin.Internal.Lifecycle;
using BugseePlugin.Internal.Privacy;
using BugseePlugin.Internal.Reports;

namespace BugseePlugin.Internal.Adapters.Ios
{
    /// <summary>
    /// What the iOS glue (<c>BGSNetBridge</c>, next/src/Bugsee.iOS.Bindings/glue/include/BGSNetBridge.h) offers managed
    /// code, as plain managed types, so every rule built on it runs in host tests. The thin implementation lives in
    /// Platforms/iOS and only converts types; it holds no logic.
    /// </summary>
    internal interface IIosBridgeNative
    {
        /// <summary>The glue's compile-time wrapper type (<c>+wrapperType</c>), compared with <c>WrapperIdentity.TypeString</c>.</summary>
        string WrapperType { get; }

        /// <summary>The glue's compile-time wrapper version (<c>+wrapperVersion</c>).</summary>
        string WrapperVersion { get; }

        /// <summary>Idempotent: the glue registers from <c>+load</c>; this only makes sure (<c>+ensureRegistered</c>).</summary>
        void EnsureRegistered();

        /// <summary>The managed receiver of lifecycle events, data requests, secure rectangles and report hooks. Set BEFORE launch.</summary>
        void SetCallbacks(IIosWrapperCallbacks? callbacks);

        /// <summary>The newest native channel, or null before registration finished. Never cache the answer.</summary>
        IIosChannelNative? GetChannel();

        /// <summary>Keeps the registered object (so no new channel). Non-string context values must already be gone.</summary>
        void RefineIdentity(string? build, IReadOnlyDictionary<string, string>? context);

        /// <summary>
        /// The glue launch helper: adds <c>wrapper_info {type "DOTNET"}</c> itself and puts <c>capture.crash-signals</c>
        /// under the options ONLY when <paramref name="crashSignals"/> is non-null. Hops to main inside.
        /// </summary>
        void Launch(string token, IReadOnlyDictionary<string, object?>? options, int? crashSignals, Action<bool>? started);

        /// <summary>Hops to main inside.</summary>
        void Stop(Action? completion);

        /// <summary>Hops to main inside. A null summary shows the plain dialog.</summary>
        void ShowReportDialog(string? summary, string? description, int severity, IReadOnlyList<string>? labels);

        /// <summary>Hops to main inside.</summary>
        void DeleteCollectedData(bool includingIntermediate, bool includingBundles, Action<bool>? completion);
    }

    /// <summary>
    /// The SDK's <c>BGSWrapperChannel</c> as plain managed calls. Everything the SDK needs is already native-shaped
    /// here (<see cref="IosNetworkEventArgs"/>, <see cref="IosBreadcrumbArgs"/>); the implementation builds the
    /// native objects and nothing else.
    /// </summary>
    internal interface IIosChannelNative
    {
        /// <summary><c>respondsToSelector:@selector(logWithTag:message:level:source:timestamp:)</c>.</summary>
        bool SupportsTimestampedLog { get; }

        /// <summary><c>respondsToSelector:@selector(currentTimeMillis)</c>, the documented probe (5.2.8).</summary>
        bool SupportsCurrentTimeMillis { get; }

        /// <summary><c>respondsToSelector:@selector(addBreadcrumb:requiresFiltering:)</c>.</summary>
        bool SupportsBreadcrumbFlag { get; }

        void Log(string? tag, string message, LogLevel level, LogSource source, long timestampMillis);

        long CurrentTimeMillis();

        void AddNetworkEvent(IosNetworkEventArgs networkEvent, bool requiresFiltering);

        void AddBreadcrumb(IosBreadcrumbArgs breadcrumb, bool requiresFiltering);
    }

    /// <summary>A <c>BugseeNetworkEvent</c> in managed terms (the native factory returns nil in 7.2.0, so the public initializer is used).</summary>
    internal sealed class IosNetworkEventArgs
    {
        public IosNetworkEventArgs(
            string id, string? method, string eventType, string? url, byte[]? body,
            IReadOnlyDictionary<string, string>? headers, long dataSize, int responseCode)
        {
            Id = id;
            Method = method;
            EventType = eventType;
            Url = url;
            Body = body;
            Headers = headers;
            DataSize = dataSize;
            ResponseCode = responseCode;
        }

        public string Id { get; }
        public string? Method { get; }

        /// <summary>The SDK's <c>bugseeNetworkEventType</c> string (<see cref="IosNetworkStages"/>).</summary>
        public string EventType { get; }

        public string? Url { get; }
        public byte[]? Body { get; }
        public IReadOnlyDictionary<string, string>? Headers { get; }
        public long DataSize { get; }
        public int ResponseCode { get; }
    }

    /// <summary>A <c>BGSBreadcrumb</c> in managed terms. Values in <see cref="Data"/> are string, bool, integral, double or null only.</summary>
    internal sealed class IosBreadcrumbArgs
    {
        public IosBreadcrumbArgs(
            string? category, string? type, string? text, int level,
            IReadOnlyDictionary<string, object?>? data, long timestampMillis)
        {
            Category = category;
            Type = type;
            Text = text;
            Level = level;
            Data = data;
            TimestampMillis = timestampMillis;
        }

        public string? Category { get; }
        public string? Type { get; }

        /// <summary>The breadcrumb text (not an exception message).</summary>
        public string? Text { get; }

        /// <summary>The iOS <c>BugseeLogLevel</c> number (<see cref="BreadcrumbLevelTable.IosValues"/>).</summary>
        public int Level { get; }

        public IReadOnlyDictionary<string, object?>? Data { get; }

        /// <summary>Epoch milliseconds; meaningful only when <see cref="UseSdkStamp"/> is false.</summary>
        public long TimestampMillis { get; }

        /// <summary>
        /// True when the stamp is 0 or negative (no usable clock): the implementation must use the no-argument
        /// <c>createBreadcrumb</c> so the SDK stamps it. A verbatim 0 would be epoch 1970 and the aggregator drops it.
        /// </summary>
        public bool UseSdkStamp => TimestampMillis <= 0;
    }

    /// <summary>What the glue's <c>BGSNetWrapperDelegate</c> forwards. Implemented by <see cref="IosWrapperCallbacks"/>.</summary>
    internal interface IIosWrapperCallbacks
    {
        /// <summary>SDK worker thread, one at a time. Must not block.</summary>
        void OnLifecycleEvent(string name, object? data);

        /// <summary>Main thread. <paramref name="reply"/> exactly once, from any thread; never block waiting for the runtime.</summary>
        void OnRequestData(string dataType, Action<string?> reply);

        /// <summary>Per frame, on the thread that snapshots it (main). Cheap, never blocks, never throws.</summary>
        SecureRectanglesAnswer OnSecureRectangles(int display);

        /// <summary>The glue never forwards while the process is terminating; <paramref name="completion"/> is always called.</summary>
        void OnBeforeReportCreated(IIosReportNative report, Action completion);

        void OnAfterReportCreated(IIosReportNative report, Action completion);
    }

    /// <summary>The report a wrapper handler edits (<c>BGSReportContract</c>), only what the proxy needs now.</summary>
    internal interface IIosReportNative : IReportLabelWriter
    {
        string ReportId { get; }

        /// <summary>"bug", "crash" or "error" (BugseeSPI.h).</summary>
        string ReportType { get; }

        string? Summary { get; set; }
        string? Description { get; set; }
        string? Email { get; set; }

        /// <summary>The native value; 0 reads "never set" on a report rebuilt from disk.</summary>
        int Severity { get; set; }

        void ClearLabels();

        /// <summary>
        /// What <c>+[Bugsee reportHandlerCompletionAwaited]</c> answered when this callback arrived: true for a live report (the SDK
        /// waits for the completion), false for a recovered one. iOS 7.2.0 calls live handlers on a background queue, never on main,
        /// so the thread no longer tells them apart. Captured when the callback arrives, on the callback thread.
        /// </summary>
        bool CompletionAwaited { get; }

        /// <summary>How many attachments the report holds now (<c>attachments.count</c>), so the 5-per-report limit counts them.</summary>
        int AttachmentCount { get; }

        /// <summary>True when the SDK accepted it (it answers nil when it refuses).</summary>
        bool AddAttachmentFromFile(string path, string name, string? mimeType, bool move);

        bool AddAttachmentFromBytes(byte[] data, string name, string? mimeType);

        void ClearAttachments();
    }

    /// <summary>Main-thread access without ever blocking a caller.</summary>
    internal interface IIosMainThread
    {
        bool IsMain { get; }

        /// <summary>Runs on main later (inline NEVER: callers that need "now when already on main" check <see cref="IsMain"/>).</summary>
        void Post(Action action);
    }

    /// <summary>Screen size in POINTS and the scale. UIKit: main thread only.</summary>
    internal interface IIosScreenProbe
    {
        bool TryRead(out DisplayGeometry geometry);
    }

    /// <summary>The SDK's own status, when something can answer. Null: unknown (nothing is bound today).</summary>
    internal interface IIosStatusSource
    {
        SdkStatus? Read();
    }

    internal enum SecureRectanglesAnswerKind
    {
        /// <summary>The managed side answers with this buffer (an empty set is still a buffer: count 0).</summary>
        Data = 0,

        /// <summary>
        /// The glue-level NSNull signal: the SDK keeps the previously published rectangles. The ONLY way to say "I could
        /// not compute it" without clearing every secure area (nil clears).
        /// </summary>
        KeepPrevious = 1,
    }

    internal readonly struct SecureRectanglesAnswer
    {
        private SecureRectanglesAnswer(SecureRectanglesAnswerKind kind, byte[]? bytes)
        {
            Kind = kind;
            Bytes = bytes;
        }

        public SecureRectanglesAnswerKind Kind { get; }
        public byte[]? Bytes { get; }

        public static SecureRectanglesAnswer WithData(byte[] bytes) =>
            new SecureRectanglesAnswer(SecureRectanglesAnswerKind.Data, bytes ?? throw new ArgumentNullException(nameof(bytes)));

        public static SecureRectanglesAnswer KeepPrevious() =>
            new SecureRectanglesAnswer(SecureRectanglesAnswerKind.KeepPrevious, null);
    }
}
