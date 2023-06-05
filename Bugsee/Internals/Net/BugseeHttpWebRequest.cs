using System;
using System.IO;
using System.Net;
using System.Runtime.Serialization;

namespace BugseePlugin.Internals.Net
{
    internal sealed class BugseeHttpWebRequest : HttpWebRequest, IBugseeNetworkBodyCapturer
    {
        private string id;
        private bool isBeforeLogged = false;
        private BufferedStream? bufferedRequestStream = null;
        private BufferedStream? bufferedAsyncRequestStream = null;
        private Tuple<byte[]?, bool, long>? capturedBodyData = null;

        private event BugseeNetworkEventBodyCapturedHandler? BodyCapturedEvent;

#pragma warning disable CS0618, CS8625, SYSLIB0014 // Type or member is obsolete
        public BugseeHttpWebRequest(Uri? uri) : base(null, new StreamingContext())
#pragma warning restore CS0618, CS8625, SYSLIB0014 // Type or member is obsolete
        {
            this.id = Guid.NewGuid().ToString();

            // TODO: should we try to call <internal> constructor here?
        }

        public string ID => id;


#region Network logging

        private void LogNetworkRequest(Exception? exception = null)
        {
            if (!isBeforeLogged)
            {
                isBeforeLogged = true;
                BugseeNetworkEventLogger.LogRequest(this, null, exception);
            }
        }

        private void LogNetworkResponse(BugseeHttpWebResponse? response, bool cancelled, bool failed, Exception? exception = null)
        {
            if (failed || (exception != null))
            {
                BugseeNetworkEventLogger.LogResponse(this, response, BugseeNetworkEventType.Error, exception);
            }
            else if (cancelled)
            {
                BugseeNetworkEventLogger.LogResponse(this, response, BugseeNetworkEventType.Cancel, exception);
            }
            else
            {
                BugseeNetworkEventLogger.LogResponse(this, response, null, exception);
            }
        }

#endregion

#region Get response sync

        public override Stream GetRequestStream()
        {
            if (bufferedRequestStream == null)
            {
                var baseStream = base.GetRequestStream();

                bufferedRequestStream = new BufferedStream(baseStream, false, BugseeGlobalOptions.MaxNetworkBodySize);
                bufferedRequestStream.StreamClosing += OnBodyCaptured;
                bufferedRequestStream.ReachedEnd += OnBodyCaptured;
            }

            return bufferedRequestStream;
        }

        public override IAsyncResult BeginGetRequestStream(AsyncCallback? callback, object? state)
        {
            return base.BeginGetRequestStream(callback, state);
        }

        public override Stream EndGetRequestStream(IAsyncResult asyncResult)
        {
            if (bufferedAsyncRequestStream == null)
            {
                var baseStream = base.EndGetRequestStream(asyncResult);

                bufferedAsyncRequestStream = new BufferedStream(baseStream, false, BugseeGlobalOptions.MaxNetworkBodySize);
                bufferedAsyncRequestStream.StreamClosing += OnBodyCapturedAsync;
                bufferedAsyncRequestStream.ReachedEnd += OnBodyCapturedAsync;
            }

            return bufferedAsyncRequestStream;
        }

        public override WebResponse GetResponse()
        {
            // HttpClient is all async. So this one seems of no use.
            return base.GetResponse();
        }

        public override IAsyncResult BeginGetResponse(AsyncCallback? callback, object? state)
        {
            IAsyncResult? result = null;

            try
            {
                result = base.BeginGetResponse(callback, state);
                LogNetworkRequest();
            }
            catch (Exception ex)
            {
                LogNetworkRequest(ex);

                throw;
            }

            // this.OnBodyCaptured(null, EventArgs.Empty);

            return result;
        }

        public override WebResponse EndGetResponse(IAsyncResult asyncResult)
        {
            BugseeHttpWebResponse? bugseeResponse = null;

            try
            {
                var baseResponse = base.EndGetResponse(asyncResult) as HttpWebResponse;
                // TODO: check whether this response can actually be null (e.g. if baseResponse is not HttpWebResponse)
                bugseeResponse = new BugseeHttpWebResponse(baseResponse!);

                TriggerRequestCaptured();

                LogNetworkResponse(bugseeResponse, false, false);
            }
            catch (WebException webEx)
            {
                var baseResponse = webEx.Response as HttpWebResponse;

                if (baseResponse != null)
                {
                    bugseeResponse = new BugseeHttpWebResponse(baseResponse);

                    LogNetworkResponse(bugseeResponse, false, true, webEx);
                }
                else
                {
                    LogNetworkResponse(null, false, true, webEx);
                }

                throw;
            }
            catch (Exception ex)
            {
                LogNetworkResponse(bugseeResponse, false, true, ex);

                throw;
            }

            return bugseeResponse;
        }

#endregion

        public void LogBegin()
        {
            this.LogNetworkRequest();
        }

        public void TriggerRequestCaptured()
        {
            bufferedRequestStream?.ForceDone();
            bufferedAsyncRequestStream?.ForceDone();
        }

        private void OnBodyCaptured(object? sender, EventArgs e)
        {
            if (bufferedRequestStream != null)
            {
                var buffer = bufferedRequestStream.GetBuffer();
                var isOverflowed = bufferedRequestStream.IsOverflowed;
                var totalLength = bufferedRequestStream.ByteLength;

                bufferedRequestStream.StreamClosing -= OnBodyCaptured;
                bufferedRequestStream.ReachedEnd -= OnBodyCaptured;

                if (BodyCapturedEvent != null)
                {
                    BodyCapturedEvent?.Invoke(isOverflowed, buffer, totalLength);
                }
                else
                {
                    // we may get here before any event handler is attached
                    // (e.g. when stream is preemptively closed). So, we
                    // cache the received data till the handler is attached.
                    capturedBodyData = new Tuple<byte[]?, bool, long>(buffer, isOverflowed, totalLength);
                }
            }
        }

        private void OnBodyCapturedAsync(object? sender, EventArgs e)
        {
            if (bufferedAsyncRequestStream != null)
            {
                var buffer = bufferedAsyncRequestStream.GetBuffer();
                var isOverflowed = bufferedAsyncRequestStream.IsOverflowed;
                var totalLength = bufferedAsyncRequestStream.ByteLength;

                bufferedAsyncRequestStream.StreamClosing -= OnBodyCapturedAsync;
                bufferedAsyncRequestStream.ReachedEnd -= OnBodyCapturedAsync;

                if (BodyCapturedEvent != null)
                {
                    BodyCapturedEvent?.Invoke(isOverflowed, buffer, totalLength);
                }
                else
                {
                    // we may get here before any event handler is attached
                    // (e.g. when stream is preemptively closed). So, we
                    // cache the received data till the handler is attached.
                    capturedBodyData = new Tuple<byte[]?, bool, long>(buffer, isOverflowed, totalLength);
                }
            }
        }

        public event BugseeNetworkEventBodyCapturedHandler BodyCaptured
        {
            add
            {
                BodyCapturedEvent += value;

                if (capturedBodyData != null)
                {
                    BodyCapturedEvent?.Invoke(capturedBodyData.Item2, capturedBodyData.Item1, capturedBodyData.Item3);
                    capturedBodyData = null;
                }
            }
            remove
            {
                BodyCapturedEvent -= value;
            }
        }
    }

    internal class BugseeHttpWebRequestCreator : IWebRequestCreate
    {
        private static bool isRegistered = false;
        private static IWebRequestCreate registrator = new BugseeHttpWebRequestCreator();


        public WebRequest Create(Uri uri)
        {
            return new BugseeHttpWebRequest(uri);
        }


        internal static void RegisterBugseeWebRequest()
        {
            if (isRegistered)
            {
                return;
            }

            // We register our creator for HTTP prefixes. Thus, calling
            // WebRequest.Create("http://...") will return instace of
            // our class
            WebRequest.RegisterPrefix(Uri.UriSchemeHttp + ":", registrator);
            WebRequest.RegisterPrefix(Uri.UriSchemeHttps + ":", registrator);

            isRegistered = true;
        }
    }
}
