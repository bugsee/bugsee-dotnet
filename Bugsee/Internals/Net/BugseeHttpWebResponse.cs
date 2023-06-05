using System;
using System.IO;
using System.Net;
using System.Runtime.ExceptionServices;
using System.Runtime.Serialization;
using System.Threading.Tasks;

namespace BugseePlugin.Internals.Net
{
    internal class BugseeHttpWebResponse : HttpWebResponse, IBugseeNetworkBodyCapturer
    {
        private static readonly SerializationInfo serializationInfo;

        private BufferedStream? bufferedResponseStream;
        private HttpWebResponse wrappedResponse;

        private MemoryStream? readAheadBufferStream;
        private ExceptionDispatchInfo? readAheadException;
        private Task? readAheadTask;

        public event BugseeNetworkEventBodyCapturedHandler? BodyCaptured;


        static BugseeHttpWebResponse()
        {
            // Hack: set values, which are then read from SerializationInfo in HttpWebResponse constructor. All these values are not used later.
            serializationInfo = new SerializationInfo(typeof(BugseeHttpWebResponse), new FormatterConverter());
            serializationInfo.AddValue("uri", null);
            serializationInfo.AddValue("contentLength", 0);
            serializationInfo.AddValue("contentType", "text");
            serializationInfo.AddValue("method", "get");
            serializationInfo.AddValue("statusDescription", null);
            serializationInfo.AddValue("cookieCollection", null);
            serializationInfo.AddValue("version", null);
            serializationInfo.AddValue("statusCode", HttpStatusCode.Accepted);
        }

#pragma warning disable CS0618 // Type or member is obsolete
        public BugseeHttpWebResponse(HttpWebResponse wrappedResponse) : base(serializationInfo, new StreamingContext(StreamingContextStates.All))
#pragma warning restore CS0618 // Type or member is obsolete
        {
            this.wrappedResponse = wrappedResponse;
        }

        public override Stream GetResponseStream()
        {
            // check whether we have an active read ahead task and if
            // we do, wait for its completion
            if (readAheadTask != null)
                readAheadTask.Wait();

            // if we already have received the response stream, return it
            // as is
            if (readAheadBufferStream != null)
                return readAheadBufferStream;

            // check whether we caught an expcetion while were fetching
            // data, and if we did, rethrow it here
            if (readAheadException != null)
                readAheadException.Throw();

            if (bufferedResponseStream == null)
            {
                var baseStream = wrappedResponse.GetResponseStream();

                bufferedResponseStream = new BufferedStream(baseStream, true, BugseeGlobalOptions.MaxNetworkBodySize);
                bufferedResponseStream.StreamClosing += OnBodyCaptured;
                bufferedResponseStream.ReachedEnd += OnBodyCaptured;
            }

            return bufferedResponseStream;
        }

        private void OnBodyCaptured(object? sender, EventArgs e)
        {
            if (bufferedResponseStream != null)
            {
                var buffer = bufferedResponseStream.GetBuffer();
                var isOverflowed = bufferedResponseStream.IsOverflowed;
                var totalLength = bufferedResponseStream.ByteLength;

                bufferedResponseStream.StreamClosing -= OnBodyCaptured;
                bufferedResponseStream.ReachedEnd -= OnBodyCaptured;

                BodyCaptured?.Invoke(isOverflowed, buffer, totalLength);
            }
        }

        internal void TryReadAhead()
        {
            // check global setting before proceeding with read ahead
            if (!BugseeGlobalOptions.IsNetworkReadAheadEnabled)
                return;

            int contentLength = 0;

            // now, we need to check content-length header
            var headers = this.Headers;
            if (headers != null)
            {
                var contentLengthString = headers[HttpRequestHeader.ContentLength];
                if (!int.TryParse(contentLengthString, out contentLength))
                    return;
            }

            // next, check the limit
            if (contentLength > BugseeGlobalOptions.MaxNetworkBodySize)
            {
                BodyCaptured?.Invoke(true, null, contentLength);
                return;
            }

            readAheadTask = Task.Run(() =>
            {
                // initialize the stream
                readAheadBufferStream = new MemoryStream(contentLength);

                // now, read the stream to its end and record the exception if
                // one being thrown
                try
                {
                    var rawResponseStream = wrappedResponse.GetResponseStream();
                    rawResponseStream.CopyTo(readAheadBufferStream);
                }
                catch (Exception e)
                {
                    readAheadBufferStream = null;
                    readAheadException = ExceptionDispatchInfo.Capture(e);
                    return;
                }

                var bodyBytes = readAheadBufferStream.ToArray();

                readAheadBufferStream.Seek(0, SeekOrigin.Begin);

                // finally notify the subscriber that we have captured body data
                BodyCaptured?.Invoke(false, bodyBytes, bodyBytes.LongLength);
            });
        }

        #region Unused items

        public override long ContentLength
        {
            get => wrappedResponse.ContentLength;
        }
        public override string ContentType
        {
            get => wrappedResponse.ContentType;
        }
        public override CookieCollection Cookies
        {
            get => wrappedResponse.Cookies;
            set => wrappedResponse.Cookies = value;
        }
        public override WebHeaderCollection Headers
        {
            get => wrappedResponse.Headers;
        }
        public override bool IsFromCache
        {
            get => wrappedResponse.IsFromCache;
        }
        public override bool IsMutuallyAuthenticated
        {
            get => wrappedResponse.IsMutuallyAuthenticated;
        }
        public override string Method
        {
            get => wrappedResponse.Method;
        }
        public override Uri ResponseUri
        {
            get => wrappedResponse.ResponseUri;
        }
        public override HttpStatusCode StatusCode
        {
            get => wrappedResponse.StatusCode;
        }
        public override string StatusDescription
        {
            get => wrappedResponse.StatusDescription;
        }
        public override bool SupportsHeaders
        {
            get => wrappedResponse.SupportsHeaders;
        }


        // public override ObjRef CreateObjRef(Type requestedType) => wrappedResponse.CreateObjRef(requestedType);

        public override void Close() => wrappedResponse?.Close();
        public override bool Equals(object? obj) => wrappedResponse?.Equals(obj) ?? false;
        public override int GetHashCode() => wrappedResponse?.GetHashCode() ?? 0;
        public override string ToString() => wrappedResponse?.ToString() ?? "";
        public new string GetResponseHeader(string headerName) => wrappedResponse?.GetResponseHeader(headerName) ?? "";
        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);

            if (disposing)
            {
                wrappedResponse?.Dispose();
            }
        }

        #endregion
    }
}
