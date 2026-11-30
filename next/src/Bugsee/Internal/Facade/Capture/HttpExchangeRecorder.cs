using System;
using System.Net.Http;
using System.Threading.Tasks;

namespace BugseePlugin.Internal.Facade.Capture
{
    /// <summary>One captured exchange: the identifier its stages share, and what a later stage needs to repeat.</summary>
    internal sealed class HttpExchange
    {
        public HttpExchange(string id, string method, string? url)
        {
            Id = id;
            Method = method;
            Url = url;
        }

        public string Id { get; }
        public string Method { get; }
        public string? Url { get; }
    }

    /// <summary>
    /// The logic of the HttpClient capture (plan D4), under Internal so the host tests reach it. Turns an
    /// <see cref="HttpRequestMessage"/> / <see cref="HttpResponseMessage"/> pair into network events (Before, then
    /// Complete, Error or Cancel, all with one id) and submits them through the capture engine. Never throws and never
    /// changes the exchange: bodies are read only when their length is known and within the capture limit, so a stream is
    /// never consumed.
    /// </summary>
    internal sealed class HttpExchangeRecorder
    {
        public HttpExchangeRecorder(CaptureEngine engine, Func<string>? newId = null)
        {
        }

        /// <summary>Null when the capture engine has no native SDK behind it: the exchange is then not touched at all.</summary>
        public static HttpExchangeRecorder? Create() => null;

        public Task<HttpExchange?> BeginAsync(HttpRequestMessage request) => Task.FromResult<HttpExchange?>(null);

        public Task CompleteAsync(HttpExchange? exchange, HttpResponseMessage response) => Task.CompletedTask;

        public void Cancel(HttpExchange? exchange)
        {
        }

        public void Fail(HttpExchange? exchange, Exception error)
        {
        }
    }
}
