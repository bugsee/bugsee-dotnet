using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using BugseePlugin.Internal.Facade.Capture;

namespace BugseePlugin
{
    /// <summary>
    /// An <see cref="HttpMessageHandler"/> that records every request that passes through it as Bugsee network events
    /// (request sent, then response, failure or cancellation) and otherwise passes the exchange through. Obtain it with
    /// <see cref="Bugsee.GetHttpMessageHandler()"/> or construct it around your own handler.
    /// </summary>
    /// <remarks>
    /// Bodies are captured only when their length is known and at most the launch option <c>MaxNetworkBodySize</c>, and
    /// only for text-like content types; a streamed (chunked) response body is not captured, because reading it would
    /// consume the stream the app is about to read. A response with a known, small, text-like body is buffered before this
    /// handler returns, which delays callers that use <c>HttpCompletionOption.ResponseHeadersRead</c> until the body has arrived;
    /// that wait honors the request's cancellation token and <c>HttpClient.Timeout</c>. Synchronous <c>HttpClient.Send</c> calls are passed through without capture.
    /// Headers such as Authorization are recorded as they are and redacted by the SDK, which always applies its network
    /// filtering to these events.
    /// Without a native SDK: a pass-through handler, nothing is recorded and the request content is not touched.
    /// </remarks>
    public sealed class BugseeHttpMessageHandler : DelegatingHandler
    {
        /// <summary>Wraps a new <see cref="HttpClientHandler"/>.</summary>
        public BugseeHttpMessageHandler()
            : base(new HttpClientHandler())
        {
        }

        /// <summary>Wraps <paramref name="innerHandler"/>; null wraps a new <see cref="HttpClientHandler"/>.</summary>
        /// <param name="innerHandler">The handler that sends the request.</param>
        public BugseeHttpMessageHandler(HttpMessageHandler? innerHandler)
            : base(innerHandler ?? new HttpClientHandler())
        {
        }

        /// <inheritdoc />
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => HttpExchangeRecorder.RunAsync(request, () => base.SendAsync(request, cancellationToken), cancellationToken);
    }
}
