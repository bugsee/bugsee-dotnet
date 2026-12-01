using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using BugseePlugin.Internal.Channel;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Safety;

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
    /// Complete, Error or Cancel, all with one id) and submits them through the capture engine, which always sets
    /// requiresFiltering so the SDK's own redaction and the app's network filter run. Never throws; a body is read only
    /// when its length is known and within the capture limit, so a stream is never consumed. Such a small, text-like body
    /// is buffered before the response is returned, which delays a ResponseHeadersRead caller until it has arrived; the
    /// buffering honors the caller's cancellation token, so it never outlives the call's timeout or token.
    /// </summary>
    internal sealed class HttpExchangeRecorder
    {
        private readonly CaptureEngine _engine;
        private readonly Func<string> _newId;

        public HttpExchangeRecorder(CaptureEngine engine, Func<string>? newId = null)
        {
            _engine = engine;
            _newId = newId ?? (() => Guid.NewGuid().ToString("N"));
        }

        /// <summary>Null when the capture engine has no native SDK behind it: the exchange is then not touched at all.</summary>
        public static HttpExchangeRecorder? Create()
        {
            var engine = FacadeRuntime.Current.CaptureEngine;
            return engine.IsAvailable ? new HttpExchangeRecorder(engine) : null;
        }

        /// <summary>Runs one exchange through <paramref name="send"/> and records its stages. The exchange's outcome (response or exception) is returned unchanged.</summary>
        public static async Task<HttpResponseMessage> RunAsync(HttpRequestMessage request, Func<Task<HttpResponseMessage>> send, CancellationToken cancellationToken = default)
        {
            var recorder = Guard.Run<HttpExchangeRecorder?>(Create, null);
            if (recorder == null)
            {
                return await send().ConfigureAwait(false);
            }

            HttpExchange? exchange;
            try
            {
                exchange = await recorder.BeginAsync(request, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            HttpResponseMessage response;
            try
            {
                response = await send().ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                recorder.Cancel(exchange);
                throw;
            }
            catch (Exception ex)
            {
                recorder.Fail(exchange, ex);
                throw;
            }
            try
            {
                await recorder.CompleteAsync(exchange, response, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                recorder.Cancel(exchange);
                response.Dispose();
                throw;
            }
            return response;
        }

        public async Task<HttpExchange?> BeginAsync(HttpRequestMessage request, CancellationToken cancellationToken = default)
        {
            try
            {
                var url = request.RequestUri?.ToString();
                var exchange = new HttpExchange(_newId(), request.Method.Method, url);
                var body = await ReadBodyAsync(request.Content, cancellationToken).ConfigureAwait(false);
                Submit(new NetworkEventRecord(
                    exchange.Id, exchange.Method, url, "Before", 0, null, HeadersOf(request.Headers, request.Content?.Headers), body.Text, body.Size, null, body.Reason));
                return exchange;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                FacadeDiagnostics.Warn(SafeError.Describe("The network capture", ex));
                return null;
            }
        }

        public async Task CompleteAsync(HttpExchange? exchange, HttpResponseMessage response, CancellationToken cancellationToken = default)
        {
            if (exchange == null)
            {
                return;
            }
            try
            {
                var body = await ReadBodyAsync(response.Content, cancellationToken).ConfigureAwait(false);
                Submit(new NetworkEventRecord(
                    exchange.Id, exchange.Method, exchange.Url, "Complete", (int)response.StatusCode, response.ReasonPhrase,
                    HeadersOf(response.Headers, response.Content?.Headers), body.Text, body.Size, null, body.Reason));
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                FacadeDiagnostics.Warn(SafeError.Describe("The network capture", ex));
            }
        }

        public void Cancel(HttpExchange? exchange)
        {
            if (exchange != null)
            {
                Submit(new NetworkEventRecord(exchange.Id, exchange.Method, exchange.Url, "Cancel", 0, null, null, null, 0));
            }
        }

        public void Fail(HttpExchange? exchange, Exception error)
        {
            if (exchange != null)
            {
                // The class name only: an exception message routinely carries the value that failed.
                Submit(new NetworkEventRecord(exchange.Id, exchange.Method, exchange.Url, "Error", 0, null, null, null, 0, SafeError.ClassName(error)));
            }
        }

        private void Submit(NetworkEventRecord record)
        {
            try
            {
                _engine.AddNetworkEvent(record);
            }
            catch (Exception ex)
            {
                FacadeDiagnostics.Warn(SafeError.Describe("The network capture", ex));
            }
        }

        private readonly struct Body
        {
            public Body(string? text, long size, string? reason)
            {
                Text = text;
                Size = size;
                Reason = reason;
            }

            public string? Text { get; }
            public long Size { get; }
            public string? Reason { get; }
        }

        private async Task<Body> ReadBodyAsync(HttpContent? content, CancellationToken cancellationToken)
        {
            if (content == null)
            {
                return new Body(null, 0, null);
            }

            long? length;
            string? mediaType;
            try
            {
                length = content.Headers.ContentLength;
                mediaType = content.Headers.ContentType?.MediaType;
            }
            catch (Exception)
            {
                return new Body(null, 0, CaptureConversions.NoBodyReasonName(BugseeNetworkEventNoBodyReason.CantReadData));
            }

            var size = length ?? 0;
            if (length == 0)
            {
                return new Body(null, 0, null);
            }
            if (string.IsNullOrEmpty(mediaType))
            {
                return new Body(null, size, CaptureConversions.NoBodyReasonName(BugseeNetworkEventNoBodyReason.NoContentType));
            }
            if (!IsText(mediaType!))
            {
                return new Body(null, size, CaptureConversions.NoBodyReasonName(BugseeNetworkEventNoBodyReason.UnsupportedContentType));
            }
            if (length == null)
            {
                // Reading it would consume a stream the app has not read yet.
                return new Body(null, 0, CaptureConversions.NoBodyReasonName(BugseeNetworkEventNoBodyReason.CantReadData));
            }
            if (length > _engine.MaxNetworkBodyBytes)
            {
                return new Body(null, size, CaptureConversions.NoBodyReasonName(BugseeNetworkEventNoBodyReason.SizeTooLarge));
            }

            try
            {
                // net8 LoadIntoBufferAsync has no token overload and a stuck read may ignore the token, so the wait is
                // abandoned on cancellation and the content is disposed to stop the read.
                using (cancellationToken.Register(static state => ((HttpContent)state!).Dispose(), content))
                {
                    await content.LoadIntoBufferAsync(_engine.MaxNetworkBodyBytes).WaitAsync(cancellationToken).ConfigureAwait(false);
                }
                var text = await content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
                return new Body(text, size, null);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception)
            {
                return new Body(null, size, CaptureConversions.NoBodyReasonName(BugseeNetworkEventNoBodyReason.CantReadData));
            }
        }

        private static bool IsText(string mediaType)
        {
            return mediaType.StartsWith("text/", StringComparison.OrdinalIgnoreCase)
                || mediaType.IndexOf("json", StringComparison.OrdinalIgnoreCase) >= 0
                || mediaType.IndexOf("xml", StringComparison.OrdinalIgnoreCase) >= 0
                || mediaType.IndexOf("javascript", StringComparison.OrdinalIgnoreCase) >= 0
                || mediaType.IndexOf("x-www-form-urlencoded", StringComparison.OrdinalIgnoreCase) >= 0
                || mediaType.IndexOf("graphql", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static IReadOnlyDictionary<string, string>? HeadersOf(HttpHeaders general, HttpHeaders? content)
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            Add(map, general);
            if (content != null)
            {
                Add(map, content);
            }
            return map.Count == 0 ? null : map;
        }

        private static void Add(Dictionary<string, string> map, HttpHeaders headers)
        {
            foreach (var pair in headers)
            {
                map[pair.Key] = string.Join(", ", pair.Value);
            }
        }
    }
}
