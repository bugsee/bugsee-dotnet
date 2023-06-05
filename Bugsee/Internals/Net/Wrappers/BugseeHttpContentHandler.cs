using System;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading.Tasks;

namespace BugseePlugin.Internals.Net.Wrappers
{
    internal sealed class BugseeHttpContentHandler
    {
        public static async Task HandleRequest(HttpRequestMessage request, IBugseeNetworkEvent netEvent)
        {
            var noBodyReason = GetNoBodyReason(request.Headers, request.Content);

            if (noBodyReason == BugseeNetworkEventNoBodyReason.None)
            {
                await CaptureBodyForRequest(request, netEvent);
            }
            else
            {
                HandleNoBodyForEvent(netEvent, noBodyReason);
            }
        }

        public static async Task HandleResponse(HttpResponseMessage response, IBugseeNetworkEvent netEvent)
        {
            var noBodyReason = GetNoBodyReason(response.Headers, response.Content);

            if (noBodyReason == BugseeNetworkEventNoBodyReason.None)
            {
                await CaptureBodyForResponse(response, netEvent);
            }
            else
            {
                HandleNoBodyForEvent(netEvent, noBodyReason);
            }
        }


        private static async Task CaptureBodyForRequest(HttpRequestMessage request, IBugseeNetworkEvent netEvent)
        {
            if (request.Content == null)
            {
                return;
            }

            var contentLength = GetContentLength(request.Headers, request.Content);
            if (contentLength > BugseeGlobalOptions.MaxNetworkBodySize)
            {
                HandleNoBodyForEvent(netEvent, BugseeNetworkEventNoBodyReason.SizeTooLarge);
                return;
            }

            await CaptureBody(request.Content, netEvent);
        }

        private static async Task CaptureBodyForResponse(HttpResponseMessage response, IBugseeNetworkEvent netEvent)
        {
            if (response.Content == null)
            {
                return;
            }

            var contentLength = GetContentLength(response.Headers, response.Content);
            if (contentLength > BugseeGlobalOptions.MaxNetworkBodySize)
            {
                HandleNoBodyForEvent(netEvent, BugseeNetworkEventNoBodyReason.SizeTooLarge);
                return;
            }

            await CaptureBody(response.Content, netEvent);
        }

        private static async Task CaptureBody(HttpContent content, IBugseeNetworkEvent netEvent)
        {
            try
            {
                // This is required to prebuffer data for multiple reads

                // NOTE: according to mono source code
                // https://github.com/mono/mono/blob/master/mcs/class/System.Net.Http/System.Net.Http/HttpContent.cs
                // Regardless of the method called (ReadAsXxxxxAsync) it fully loads
                // the whole response into fixed memory buffer (MemoryStream) and then
                // reads it from there when user requests it.
                await content.LoadIntoBufferAsync();
            }
            catch (Exception e)
            {
                if (e is HttpRequestException)
                {
                    // We've failed to load data into allocated buffer
                    HandleNoBodyForEvent(netEvent, BugseeNetworkEventNoBodyReason.SizeTooLarge);
                    return;
                }
            }

            try
            {
                var byteData = await content.ReadAsByteArrayAsync().ConfigureAwait(false);

                if (byteData != null)
                {
                    if (byteData.Length > BugseeGlobalOptions.MaxNetworkBodySize)
                    {
                        HandleNoBodyForEvent(netEvent, BugseeNetworkEventNoBodyReason.SizeTooLarge);
                        return;
                    }

                    // Use another try here as we don't want to crash the whole
                    // interception flow
                    try
                    {
                        if (content.Headers != null && content.Headers.ContentEncoding != null)
                        {
                            var encoding = content.Headers.ContentEncoding.FirstOrDefault<string>();
                            byteData = Utils.DecodeCompressedBytes(byteData, encoding);
                        }
                    }
                    catch { }

                    HandleBodyForEvent(netEvent, byteData);
                }
                else
                {
                    HandleNoBodyForEvent(netEvent, BugseeNetworkEventNoBodyReason.CantReadData);
                }
            }
            catch
            {
                HandleNoBodyForEvent(netEvent, BugseeNetworkEventNoBodyReason.CantReadData);
            }
        }

        private static BugseeNetworkEventNoBodyReason GetNoBodyReason(HttpHeaders headers, HttpContent? content)
        {
            if (headers != null)
            {
                var contentType = "";

                if ((content?.Headers != null) && (content?.Headers.ContentType != null))
                {
                    contentType = content.Headers.ContentType.MediaType;
                }

                if (string.IsNullOrEmpty(contentType))
                {
                    contentType = HttpUtils.GetHeaderValue(headers, "Content-Type");
                }

                if (string.IsNullOrEmpty(contentType))
                {
                    return BugseeNetworkEventNoBodyReason.NoContentType;
                }

                if (!Utils.IsSupportedMediaType(contentType))
                {
                    return BugseeNetworkEventNoBodyReason.UnsupportedContentType;
                }

                return BugseeNetworkEventNoBodyReason.None;
            }

            return BugseeNetworkEventNoBodyReason.NoContentType;
        }

        private static long GetContentLength(HttpHeaders headers, HttpContent content)
        {
            if (headers != null)
            {
                long contentLength = -1;

                if ((content?.Headers != null) && content.Headers.ContentLength.HasValue)
                {
                    contentLength = content.Headers.ContentLength.Value;
                }

                if (contentLength == -1)
                {
                    var contentLengthHeader = HttpUtils.GetHeaderValue(headers, "Content-Length");

                    if (string.IsNullOrEmpty(contentLengthHeader))
                    {
                        return -1;
                    }

                    if (!long.TryParse(contentLengthHeader, out contentLength))
                    {
                        contentLength = -1;
                    }
                }

                return contentLength;
            }

            return -1;
        }

        private static void HandleBodyForEvent(IBugseeNetworkEvent netEvent, byte[]? data)
        {
            if (data != null)
            {
                var managedEvent = netEvent as ManagedBugseeNetworkEvent;
                if (managedEvent != null)
                {
                    var newEvent = new ManagedBugseeNetworkEvent(managedEvent);

                    var isOverflowed = data.Length > BugseeGlobalOptions.MaxNetworkBodySize;

                    if (isOverflowed)
                    {
                        newEvent.NoBodyReason = BugseeNetworkEventNoBodyReason.SizeTooLarge;
                    }
                    else
                    {
                        newEvent.ByteSize = data.Length;
                        newEvent.Body = System.Text.Encoding.Default.GetString(data);
                    }

                    BugseeNetworkEventLogger.LogRawNetworkEvent(newEvent, true);
                }
            }
        }

        private static void HandleNoBodyForEvent(IBugseeNetworkEvent netEvent, BugseeNetworkEventNoBodyReason noBodyReason)
        {
            var managedEvent = netEvent as ManagedBugseeNetworkEvent;
            if (managedEvent != null)
            {
                var newEvent = new ManagedBugseeNetworkEvent(managedEvent);

                if (newEvent.Body == null)
                {
                    // set this only if we don't have body
                    newEvent.NoBodyReason = noBodyReason;
                }

                BugseeNetworkEventLogger.LogRawNetworkEvent(newEvent, true);
            }
        }
    }
}
