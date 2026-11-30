using System.Collections.Generic;

namespace BugseePlugin
{
    /// <summary>Stage of a captured network exchange.</summary>
    public enum BugseeNetworkEventType
    {
        /// <summary>The request was sent.</summary>
        Before = 0,

        /// <summary>The response arrived.</summary>
        Complete = 1,

        /// <summary>The request was canceled.</summary>
        Cancel = 2,

        /// <summary>The request failed.</summary>
        Error = 3,
    }

    /// <summary>Why a captured exchange carries no body.</summary>
    public enum BugseeNetworkEventNoBodyReason
    {
        /// <summary>There is a body, or no reason was given.</summary>
        None = 0,

        /// <summary>The body is larger than the capture limit.</summary>
        SizeTooLarge = 1,

        /// <summary>The content type is not one Bugsee records.</summary>
        UnsupportedContentType = 2,

        /// <summary>There is no content type.</summary>
        NoContentType = 3,

        /// <summary>The body could not be read.</summary>
        CantReadData = 4,
    }

    /// <summary>A captured network event as a network filter sees it. Change it to redact, or pass null to the decision handler to drop it.</summary>
    /// <remarks>Without a native SDK: filters are stored and never invoked.</remarks>
    public interface IBugseeNetworkEvent
    {
        /// <summary>Identifies the exchange; the stages of one request share it. Read-only: a filter cannot re-key an event.</summary>
        string Id { get; }

        /// <summary>The URL.</summary>
        string? Url { get; set; }

        /// <summary>The URL this request was redirected from, when it was.</summary>
        string? RedirectedFromURL { get; set; }

        /// <summary>The body, as text.</summary>
        object? Body { get; set; }

        /// <summary>The error description of a failed exchange.</summary>
        string? Error { get; set; }

        /// <summary>The short error description of a failed exchange.</summary>
        string? ShortError { get; set; }

        /// <summary>The headers.</summary>
        IDictionary<string, string>? Headers { get; set; }

        /// <summary>The HTTP method.</summary>
        string? Method { get; set; }

        /// <summary>Why there is no body.</summary>
        BugseeNetworkEventNoBodyReason NoBodyReason { get; set; }

        /// <summary>The stage.</summary>
        BugseeNetworkEventType BugseeNetworkEventType { get; set; }

        /// <summary>The HTTP status code, or 0.</summary>
        int ResponseCode { get; set; }

        /// <summary>The size of the body in bytes.</summary>
        long ByteSize { get; set; }

        /// <summary>The time in milliseconds on the SDK clock, or 0 when the SDK stamps it.</summary>
        long Timestamp { get; set; }

        /// <summary>Whether this event supplements an earlier one of the same Id.</summary>
        bool IsOverride { get; set; }

        /// <summary>Whether a filter already ran on it.</summary>
        bool IsFiltered { get; set; }
    }

    /// <summary>The ready-made <see cref="IBugseeNetworkEvent"/>.</summary>
    /// <remarks>Without a native SDK: a plain data object.</remarks>
    public sealed class BugseeNetworkEventInfo : IBugseeNetworkEvent
    {
        /// <summary>Creates an event.</summary>
        /// <param name="id">The exchange identifier; null becomes an empty string.</param>
        public BugseeNetworkEventInfo(string? id)
        {
            Id = id ?? string.Empty;
        }

        /// <inheritdoc />
        public string Id { get; }

        /// <inheritdoc />
        public string? Url { get; set; }

        /// <inheritdoc />
        public string? RedirectedFromURL { get; set; }

        /// <inheritdoc />
        public object? Body { get; set; }

        /// <inheritdoc />
        public string? Error { get; set; }

        /// <inheritdoc />
        public string? ShortError { get; set; }

        /// <inheritdoc />
        public IDictionary<string, string>? Headers { get; set; }

        /// <inheritdoc />
        public string? Method { get; set; }

        /// <inheritdoc />
        public BugseeNetworkEventNoBodyReason NoBodyReason { get; set; }

        /// <inheritdoc />
        public BugseeNetworkEventType BugseeNetworkEventType { get; set; }

        /// <inheritdoc />
        public int ResponseCode { get; set; }

        /// <inheritdoc />
        public long ByteSize { get; set; }

        /// <inheritdoc />
        public long Timestamp { get; set; }

        /// <inheritdoc />
        public bool IsOverride { get; set; }

        /// <inheritdoc />
        public bool IsFiltered { get; set; }
    }

    /// <summary>Delivers the decision of a network filter: the (possibly changed) event to keep it, null to drop it. Only the first call counts.</summary>
    /// <param name="networkEvent">The event to record, or null to drop it.</param>
    public delegate void BugseeNetworkEventFilterDecisionHandler(IBugseeNetworkEvent? networkEvent);

    /// <summary>A network filter that decides through a callback, possibly later and on another thread.</summary>
    /// <param name="networkEvent">The event the SDK is about to record.</param>
    /// <param name="decision">Call it once with the event to keep, or with null to drop it.</param>
    public delegate void BugseeNetworkEventFilterHandler(IBugseeNetworkEvent networkEvent, BugseeNetworkEventFilterDecisionHandler decision);
}
