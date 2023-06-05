using System;
using System.Collections.Generic;

namespace BugseePlugin.Internals.Net
{
    internal sealed class BugseeNetworkEventLogger
    {
        private static BugseeNetworkEventFilterHandler? networkEventFiltrationHandler = null;
        private static BugseeNetworkEventRegistrationHandler? networkEventRegistrationHandler = null;


        public static void SetNetworkFilterHandler(BugseeNetworkEventFilterHandler handler)
        {
            networkEventFiltrationHandler = handler;
        }

        public static void SetNetworkEventRegistrationHandler(BugseeNetworkEventRegistrationHandler handler)
        {
            networkEventRegistrationHandler = handler;
        }


        public static void LogRequest(BugseeHttpWebRequest request, BugseeNetworkEventType? overrideType, Exception? exception = null)
        {
            if (BugseeGlobalOptions.IsNetworkEnabled)
            {
                LogFromWebRequest(request, overrideType, exception);
            }
        }

        public static void LogResponse(BugseeHttpWebRequest request, BugseeHttpWebResponse? response, BugseeNetworkEventType? overrideType, Exception? exception = null)
        {
            if (BugseeGlobalOptions.IsNetworkEnabled)
            {
                LogFromWebResponse(request, response, overrideType, exception);
            }
        }

        public static void LogRawNetworkEvent(IBugseeNetworkEvent netEvent, bool isOverride)
        {
            LogNetworkEvent(netEvent, isOverride);
        }


        private static void LogFromWebRequest(BugseeHttpWebRequest request, BugseeNetworkEventType? overrideType, Exception? exception)
        {
            IBugseeNetworkEvent netEvent = new ManagedBugseeNetworkEvent(request.ID);

            FillCommonData(ref netEvent, request, exception);

            HandleDataStream(ref netEvent, request);

            LogNetworkEvent(netEvent, false);
        }

        private static void LogFromWebResponse(BugseeHttpWebRequest request, BugseeHttpWebResponse? response, BugseeNetworkEventType? overrideType, Exception? exception)
        {
            IBugseeNetworkEvent netEvent = new ManagedBugseeNetworkEvent(request.ID);

            FillCommonData(ref netEvent, request, response, exception);

            if (overrideType != null)
            {
                netEvent.BugseeNetworkEventType = overrideType.Value;
            }

            HandleDataStream(ref netEvent, response);

            LogNetworkEvent(netEvent, false);
        }


        private static void FillCommonData(ref IBugseeNetworkEvent netEvent, BugseeHttpWebRequest request, Exception? exception)
        {
            if (request != null)
            {
                netEvent.Url = request.RequestUri.ToString();
                netEvent.Method = request.Method;
                netEvent.BugseeNetworkEventType = BugseeNetworkEventType.Before;
                netEvent.Headers = Utils.NameValueCollectionToDictionaryWithoutNulls(request.Headers, StringComparer.InvariantCultureIgnoreCase);

                if (!request.Address.Equals(request.RequestUri))
                {
                    netEvent.RedirectedFromURL = request.RequestUri.ToString();
                }

                if (netEvent.Headers.ContainsKey("Content-Length"))
                {
                    var contentLengthString = netEvent.Headers["Content-Length"];
                    if (int.TryParse(contentLengthString, out int contentLength))
                    {
                        netEvent.ByteSize = contentLength;
                    }
                }
            }

            if (exception != null)
            {
                netEvent.Error = new Dictionary<string, string>();
                netEvent.Error.Add("Exception: ", exception.ToString());

                netEvent.BugseeNetworkEventType = BugseeNetworkEventType.Error;
            }
        }

        private static void FillCommonData(ref IBugseeNetworkEvent netEvent, BugseeHttpWebRequest request, BugseeHttpWebResponse? response, Exception? exception)
        {
            if (response != null)
            {
                var statusCode = (int)response.StatusCode;

                netEvent.Url = response.ResponseUri.ToString();
                netEvent.Method = response.Method;
                netEvent.ResponseCode = statusCode;
                netEvent.Headers = Utils.NameValueCollectionToDictionaryWithoutNulls(response.Headers, StringComparer.InvariantCultureIgnoreCase);

                if (Utils.IsResponseSuccessful(statusCode))
                {
                    netEvent.BugseeNetworkEventType = BugseeNetworkEventType.Complete;
                }
                else
                {
                    netEvent.BugseeNetworkEventType = BugseeNetworkEventType.Error;
                    netEvent.ShortError = response.StatusDescription;
                }

                if (!response.ResponseUri.Equals(request.RequestUri))
                {
                    netEvent.RedirectedFromURL = request.RequestUri.ToString();
                }

                if (netEvent.Headers.ContainsKey("Content-Length"))
                {
                    var contentLengthString = netEvent.Headers["Content-Length"];
                    if (int.TryParse(contentLengthString, out int contentLength))
                    {
                        netEvent.ByteSize = contentLength;
                    }
                }
            }
            else
            {
                netEvent.Url = request.RequestUri.ToString();
                netEvent.Method = request.Method;
            }

            if (exception != null)
            {
                netEvent.Error = new Dictionary<string, string>();
                netEvent.Error.Add("Exception: ", exception.ToString());

                // We have exception, switch to Error
                netEvent.BugseeNetworkEventType = BugseeNetworkEventType.Error;
            }
        }


        private static void HandleDataStream(ref IBugseeNetworkEvent netEvent, BugseeHttpWebRequest? request)
        {
            if (request != null)
            {
                if (string.IsNullOrEmpty(request.ContentType))
                {
                    netEvent.NoBodyReason = BugseeNetworkEventNoBodyReason.NoContentType;
                }
                else if (!Utils.IsSupportedMediaType(request.ContentType.ToLower()))
                {
                    netEvent.NoBodyReason = BugseeNetworkEventNoBodyReason.UnsupportedContentType;
                }
                else
                {
                    CaptureBodyForEvent(netEvent, request);
                }
            }
        }

        private static void HandleDataStream(ref IBugseeNetworkEvent netEvent, BugseeHttpWebResponse? response)
        {
            if (response != null)
            {
                if (string.IsNullOrEmpty(response.ContentType))
                {
                    netEvent.NoBodyReason = BugseeNetworkEventNoBodyReason.NoContentType;
                }
                else if (!Utils.IsSupportedMediaType(response.ContentType.ToLower()))
                {
                    netEvent.NoBodyReason = BugseeNetworkEventNoBodyReason.UnsupportedContentType;
                }
                else
                {
                    CaptureBodyForEvent(netEvent, response);
                }
            }
        }


        private static void CaptureBodyForEvent(IBugseeNetworkEvent netEvent, IBugseeNetworkBodyCapturer bodyCapturer)
        {
            try
            {
                // We need such constructs to guarantee that our handler will be detached (no memory leaks!)
                BugseeNetworkEventBodyCapturedHandler? handler = null;

                handler = (isOverflowed, bodyBytes, totalLength) =>
                {
                    bodyCapturer.BodyCaptured -= handler;

                    if (isOverflowed)
                    {
                        netEvent.NoBodyReason = BugseeNetworkEventNoBodyReason.SizeTooLarge;
                    }

                    // if body is encoded, we need to decode it
                    if (netEvent.Headers != null && netEvent.Headers.ContainsKey("Content-Encoding"))
                    {
                        var decodedBytes = Utils.DecodeCompressedBytes(bodyBytes, netEvent.Headers["Content-Encoding"]);
                        netEvent.Body = decodedBytes ?? Array.Empty<byte>();
                    }

                    netEvent.ByteSize = totalLength;

                    LogNetworkEvent(netEvent, true);
                };

                bodyCapturer.BodyCaptured += handler;
            }
            catch (Exception) { }
        }


        private static void LogNetworkEvent(IBugseeNetworkEvent netEvent, bool isOverride)
        {
            if (networkEventFiltrationHandler != null)
            {
                ExecuteNetworkFilterCallback(netEvent, (IBugseeNetworkEvent resultEvent) => DoLogNetworkEventInternal(resultEvent, isOverride));
            }
            else
            {
                DoLogNetworkEventInternal(netEvent, isOverride);
            }
        }

        private static void DoLogNetworkEventInternal(IBugseeNetworkEvent netEvent, bool isOverride)
        {
            if (networkEventRegistrationHandler != null)
            {
                try
                {
                    networkEventRegistrationHandler.Invoke(netEvent, isOverride);
                }
                catch (Exception e)
                {
                    global::BugseePlugin.Bugsee.Log($"Bugsee: Network event registration failed: {e.Message}", BugseeLogLevel.Error);
                }
            }
        }

        private static void ExecuteNetworkFilterCallback(IBugseeNetworkEvent netEvent, Action<IBugseeNetworkEvent> callback)
        {
            if (networkEventFiltrationHandler != null)
            {
                try
                {
                    networkEventFiltrationHandler.Invoke(netEvent, (IBugseeNetworkEvent resultNetworkEvent) =>
                    {
                        if (resultNetworkEvent != null)
                        {
                            callback(resultNetworkEvent);
                        }
                    });

                }
                catch (Exception e)
                {
                    global::BugseePlugin.Bugsee.Log($"Bugsee: Network callback execution failed: {e.Message}", BugseeLogLevel.Error);
                }
            }
            else
            {
                callback(netEvent);
            }
        }
    }
}
