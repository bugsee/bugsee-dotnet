using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace BugseePlugin.Internals.Net.Wrappers
{
    internal class BugseeHttpClientHandlerWrapper : HttpMessageHandler
    {
        private readonly HttpMessageHandler wrappedHandler;

        public BugseeHttpClientHandlerWrapper() : this(null) { }
        public BugseeHttpClientHandlerWrapper(HttpMessageHandler? handlerToWrap)
        {
            this.wrappedHandler = handlerToWrap ?? new HttpClientHandler();
        }


        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var id = Guid.NewGuid().ToString();

            await CreateRequestEvent(id, request);

            var objectResult = Reflection.InvokePrivateMethod(wrappedHandler, "SendAsync", request, cancellationToken);
            var taskResult = objectResult as Task<HttpResponseMessage>;
            var result = await taskResult!;

            await CreateResponseEvent(id, request, result);

            return result;
        }


        private async Task CreateRequestEvent(string id, HttpRequestMessage? request)
        {
            if (!BugseeGlobalOptions.IsNetworkEnabled || request == null)
            {
                return;
            }

            var netEvent = new ManagedBugseeNetworkEvent()
            {
                Id = id,
                Url = request?.RequestUri?.ToString(),
                Method = request?.Method?.Method,
                BugseeNetworkEventType = BugseeNetworkEventType.Before,
                Timestamp = DateTimeOffset.Now.ToUnixTimeMilliseconds(),
                Headers = HttpUtils.GetHeadersDictionary(request)
            };

            BugseeNetworkEventLogger.LogRawNetworkEvent(netEvent, false);

            if (request != null)
            {
                await BugseeHttpContentHandler.HandleRequest(request, netEvent);
            }
        }

        private async Task CreateResponseEvent(string id, HttpRequestMessage originalRequest, HttpResponseMessage response)
        {
            if (!BugseeGlobalOptions.IsNetworkEnabled)
            {
                return;
            }

            var netEvent = new ManagedBugseeNetworkEvent()
            {
                Id = id,
                Url = response?.RequestMessage?.RequestUri?.ToString(),
                Timestamp = DateTimeOffset.Now.ToUnixTimeMilliseconds(),
                ResponseCode = (int)(response?.StatusCode ?? 0),
                Method = response?.RequestMessage?.Method?.Method ?? "",
                Headers = HttpUtils.GetHeadersDictionary(response)
            };

            if (response != null)
            {
                if (response?.RequestMessage?.RequestUri?.Equals(originalRequest.RequestUri) != true)
                {
                    netEvent.RedirectedFromURL = originalRequest.RequestUri?.ToString();
                }

                if (response?.IsSuccessStatusCode == true)
                {
                    netEvent.BugseeNetworkEventType = BugseeNetworkEventType.Complete;
                }
                else
                {
                    netEvent.BugseeNetworkEventType = BugseeNetworkEventType.Error;
                    netEvent.ShortError = response?.ReasonPhrase;

                    if (string.IsNullOrEmpty(netEvent.ShortError))
                    {
                        // Fallback to status code, if reason phrase is not availabale or empty
                        netEvent.ShortError = $"ERROR {response?.StatusCode}";
                    }
                }
            }

            BugseeNetworkEventLogger.LogRawNetworkEvent(netEvent, false);

            if (response != null)
            {
                await BugseeHttpContentHandler.HandleResponse(response, netEvent);
            }
        }
    }
}
