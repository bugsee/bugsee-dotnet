using System;
using System.Collections.Generic;


namespace BugseePlugin
{
    /// <summary>
    /// Bugsee network event
    /// </summary>
    public interface IBugseeNetworkEvent
    {
        /// <summary>
        /// Unique identifier for the request this event belongs to.
        /// This must be equal for all events of the same request.
        /// </summary>
        /// <value>The identifier.</value>
        string Id { get; }

        /// <summary>
        /// Gets or sets the URL.
        /// </summary>
        /// <value>The URL.</value>
        string? Url { get; set; }

        /// <summary>
        /// Gets or sets the redirected from URL.
        /// </summary>
        /// <value>The redirected from URL.</value>
        string? RedirectedFromURL { get; set; }

        /// <summary>
        /// Gets or sets the body.
        /// </summary>
        /// <value>The body.</value>
        object? Body { get; set; }

        /// <summary>
        /// Gets or sets the error.
        /// </summary>
        /// <value>The error.</value>
        IDictionary<string, string>? Error { get; set; }

        /// <summary>
        /// Short error message
        /// </summary>
        /// <value>The short error message</value>
        string? ShortError { get; set; }

        /// <summary>
        /// Gets or sets the headers.
        /// </summary>
        /// <value>The headers.</value>
        IDictionary<string, string>? Headers { get; set; }

        /// <summary>
        /// Gets or sets the method.
        /// </summary>
        /// <value>The method.</value>
        string? Method { get; set; }

        /// <summary>
        /// Gets or sets the no body reason.
        /// </summary>
        /// <value>The no body reason.</value>
        BugseeNetworkEventNoBodyReason? NoBodyReason { get; set; }

        /// <summary>
        /// Gets or sets the type of the bugsee network event.
        /// </summary>
        /// <value>The type of the bugsee network event.</value>
        BugseeNetworkEventType? BugseeNetworkEventType { get; set; }

        /// <summary>
        /// Gets or sets the response code.
        /// </summary>
        /// <value>The response code.</value>
        int ResponseCode { get; set; }

        /// <summary>
        /// Size of the body (if present) in bytes
        /// </summary>
        /// <value>The size of the byte.</value>

        long ByteSize { get; set; }

        /// <summary>
        /// Exact time when event was raised
        /// </summary>
        /// <value>The timestamp.</value>
        long Timestamp { get; }

        /// <summary>
        /// Flag which indicates whether this event will override
        /// previously captured one with the same ID
        /// </summary>
        bool IsOverride { get; }

        /// <summary>
        /// Flag which indicates whether this event was already filtered
        /// and if not, it's eligible for being sent to the filter
        /// callback
        /// </summary>
        bool IsFiltered { get; set; }

        /// <summary>
        /// Gets and casts body to the specifie type. Will throw an exception if cast fails.
        /// </summary>
        /// <returns>Body casted to the specified type</returns>
        /// <typeparam name="T">Type to cast body to</typeparam>
        T? GetBodyAs<T>();
    }
}
