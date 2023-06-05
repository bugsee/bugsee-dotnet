using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Security;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Threading;
using System.Threading.Tasks;

namespace BugseePlugin.Internals.Net
{
    internal class BugseeHttpClientHandler : HttpMessageHandler
    {
        static long groupCounter;
        private static int wreqApiType = 0;

        bool allowAutoRedirect;
        DecompressionMethods automaticDecompression;
        CookieContainer? cookieContainer;
        ICredentials? credentials;
        int maxAutomaticRedirections;
        long maxRequestContentBufferSize;
        bool preAuthenticate;
        IWebProxy? proxy;
        bool useCookies;
        bool useDefaultCredentials;
        bool useProxy;
        ClientCertificateOption certificate;
        bool requestSent;
        string connectionGroupName;
        bool disposed;

        public BugseeHttpClientHandler()
        {
            allowAutoRedirect = true;
            maxAutomaticRedirections = 50;
            maxRequestContentBufferSize = int.MaxValue;
            useCookies = true;
            useProxy = true;
            connectionGroupName = "BugseeHttpClientHandler" + Interlocked.Increment(ref groupCounter);
        }

        internal void ValidateCanModify()
        {
            if (requestSent)
                throw new InvalidOperationException(
                    "This instance has already started one or more requests. " +
                    "Properties can only be modified before sending the first request.");
        }

        public bool AllowAutoRedirect
        {
            get
            {
                return allowAutoRedirect;
            }
            set
            {
                ValidateCanModify();
                allowAutoRedirect = value;
            }
        }

        public DecompressionMethods AutomaticDecompression
        {
            get
            {
                return automaticDecompression;
            }
            set
            {
                ValidateCanModify();
                automaticDecompression = value;
            }
        }

        public ClientCertificateOption ClientCertificateOptions
        {
            get
            {
                return certificate;
            }
            set
            {
                ValidateCanModify();
                certificate = value;
            }
        }

        public CookieContainer CookieContainer
        {
            get
            {
                return cookieContainer ?? (cookieContainer = new CookieContainer());
            }
            set
            {
                ValidateCanModify();
                cookieContainer = value;
            }
        }

        public ICredentials? Credentials
        {
            get
            {
                return credentials;
            }
            set
            {
                ValidateCanModify();
                credentials = value;
            }
        }

        public int MaxAutomaticRedirections
        {
            get
            {
                return maxAutomaticRedirections;
            }
            set
            {
                ValidateCanModify();
                if (value <= 0)
                    throw new ArgumentOutOfRangeException();

                maxAutomaticRedirections = value;
            }
        }

        public long MaxRequestContentBufferSize
        {
            get
            {
                return maxRequestContentBufferSize;
            }
            set
            {
                ValidateCanModify();
                if (value < 0)
                    throw new ArgumentOutOfRangeException();

                maxRequestContentBufferSize = value;
            }
        }

        public bool PreAuthenticate
        {
            get
            {
                return preAuthenticate;
            }
            set
            {
                ValidateCanModify();
                preAuthenticate = value;
            }
        }

        public IWebProxy? Proxy
        {
            get
            {
                return proxy;
            }
            set
            {
                ValidateCanModify();
                if (!UseProxy)
                    throw new InvalidOperationException();

                proxy = value;
            }
        }

        public virtual bool SupportsAutomaticDecompression
        {
            get
            {
                return true;
            }
        }

        public virtual bool SupportsProxy
        {
            get
            {
                return true;
            }
        }

        public virtual bool SupportsRedirectConfiguration
        {
            get
            {
                return true;
            }
        }

        public bool UseCookies
        {
            get
            {
                return useCookies;
            }
            set
            {
                ValidateCanModify();
                useCookies = value;
            }
        }

        public bool UseDefaultCredentials
        {
            get
            {
                return useDefaultCredentials;
            }
            set
            {
                ValidateCanModify();
                useDefaultCredentials = value;
            }
        }

        public bool UseProxy
        {
            get
            {
                return useProxy;
            }
            set
            {
                ValidateCanModify();
                useProxy = value;
            }
        }

        private void DetectWebRequestApiType(HttpWebRequest wrequest)
        {
            if (wreqApiType == 0)
            {
                var fieldType = Reflection.GetPrivateFieldType(wrequest, "ResendContentFactory");
                if (fieldType != null)
                {
                    wreqApiType = (fieldType.Name.IndexOf("Action", StringComparison.InvariantCulture) > -1) ? 1 : 2;
                }
                else
                {
                    wreqApiType = -1;
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && !disposed)
            {
                Volatile.Write(ref disposed, true);

                // ServicePointManager.CloseConnectionGroup(connectionGroupName);
                Reflection.InvokePrivateMethod(typeof(ServicePointManager), "CloseConnectionGroup", connectionGroupName);
            }

            base.Dispose(disposing);
        }

        internal virtual HttpWebRequest CreateWebRequest(HttpRequestMessage request)
        {
            var wr = new BugseeHttpWebRequest(request.RequestUri);

            //wr.ThrowOnError = false;
            Reflection.SetPrivateField(wr, "ThrowOnError", false);

            wr.AllowWriteStreamBuffering = false;

            wr.ConnectionGroupName = connectionGroupName;
            wr.Method = request.Method.Method;
            wr.ProtocolVersion = request.Version;

            if (wr.ProtocolVersion == HttpVersion.Version10)
            {
                wr.KeepAlive = Reflection.GetPrivateField<bool>(request.Headers, "ConnectionKeepAlive", false);
            }
            else
            {
                wr.KeepAlive = request.Headers.ConnectionClose != true;
            }

            if (allowAutoRedirect)
            {
                wr.AllowAutoRedirect = true;
                wr.MaximumAutomaticRedirections = maxAutomaticRedirections;
            }
            else
            {
                wr.AllowAutoRedirect = false;
            }

            wr.AutomaticDecompression = automaticDecompression;
            wr.PreAuthenticate = preAuthenticate;

            if (useCookies)
            {
                // It cannot be null or allowAutoRedirect won't work
                wr.CookieContainer = CookieContainer;
            }

            if (useDefaultCredentials)
            {
                wr.UseDefaultCredentials = true;
            }
            else
            {
                wr.Credentials = credentials;
            }

            if (useProxy)
            {
                wr.Proxy = proxy;
            }
            else
            {
                // Disables default WebRequest.DefaultWebProxy value
                wr.Proxy = null;
            }

            wr.ServicePoint.Expect100Continue = request.Headers.ExpectContinue == true;

            // Add request headers
            var headers = wr.Headers;
            foreach (var header in request.Headers)
            {
                var values = header.Value;
                if (header.Key == "Host")
                {
                    //
                    // Host must be explicitly set for HttpWebRequest
                    //
                    if (request.Headers != null && request.Headers.Host != null)
                    {
                        wr.Host = request.Headers.Host;
                    }
                    continue;
                }

                if (header.Key == "Transfer-Encoding")
                {
                    //
                    // Chunked Transfer-Encoding is set for HttpWebRequest later when Content length is checked
                    //
                    values = values.Where(l => l != "chunked");
                }

                var values_formated = HttpUtils.GetSingleHeaderString(header.Key, values);
                if (values_formated == null)
                    continue;

                try
                {
                    Reflection.InvokePrivateMethod(headers, "AddInternal", header.Key, values_formated);
                }
                catch (Exception) { }
            }

            return wr;
        }

        HttpResponseMessage CreateResponseMessage(HttpWebResponse wr, HttpRequestMessage requestMessage, CancellationToken cancellationToken)
        {
            var response = new HttpResponseMessage(wr.StatusCode);
            response.RequestMessage = requestMessage;
            response.ReasonPhrase = wr.StatusDescription;
            response.Content = new StreamContent(wr.GetResponseStream());

            var headers = wr.Headers;
            for (int i = 0; i < headers.Count; ++i)
            {
                var key = headers.GetKey(i);
                var value = headers.GetValues(i);

                HttpHeaders item_headers;
                if (HttpUtils.GetKnownHeaderKind(key) == HttpHeaderKind.Content)
                    item_headers = response.Content.Headers;
                else
                    item_headers = response.Headers;

                if (value != null)
                {
                    item_headers.TryAddWithoutValidation(key, value);
                }
            }

            requestMessage.RequestUri = wr.ResponseUri;

            return response;
        }

        static bool MethodHasBody(HttpMethod method)
        {
            switch (method.Method)
            {
                case "HEAD":
                case "GET":
                case "MKCOL":
                case "CONNECT":
                case "TRACE":
                    return false;
                default:
                    return true;
            }
        }

        protected async override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (disposed)
                throw new ObjectDisposedException(GetType().ToString());

            Volatile.Write(ref requestSent, true);
            HttpWebRequest wrequest = CreateWebRequest(request);
            HttpWebResponse? wresponse = null;

            try
            {
                using (cancellationToken.Register(l => (l as HttpWebRequest)?.Abort(), wrequest))
                {
                    var content = request.Content;
                    if (content != null)
                    {
                        var headers = wrequest.Headers;

                        foreach (var header in content.Headers)
                        {
                            foreach (var value in header.Value)
                            {
                                // headers.AddInternal(header.Key, value);
                                Reflection.InvokePrivateMethod(headers, "AddInternal", header.Key, value);
                            }
                        }

                        if (request.Headers.TransferEncodingChunked == true)
                        {
                            wrequest.SendChunked = true;
                        }
                        else
                        {
                            //
                            // Content length has to be set because HttpWebRequest is running without buffering
                            //
                            var contentLength = content.Headers.ContentLength;
                            if (contentLength != null)
                            {
                                wrequest.ContentLength = contentLength.Value;
                            }
                            else
                            {
                                if (MaxRequestContentBufferSize == 0)
                                    throw new InvalidOperationException("The content length of the request content can't be determined. Either set TransferEncodingChunked to true, load content into buffer, or set MaxRequestContentBufferSize.");

                                await content.LoadIntoBufferAsync(MaxRequestContentBufferSize).ConfigureAwait(false);
                                wrequest.ContentLength = content.Headers?.ContentLength ?? 0L;
                            }
                        }

                        DetectWebRequestApiType(wrequest);

                        if (wreqApiType == 1)
                        {
                            Reflection.SetPrivateField(wrequest, "ResendContentFactory", new Action<System.IO.Stream>((ms) => Reflection.InvokePrivateMethod(content, "CopyToAsync", ms)));
                        }
                        else if (wreqApiType == 2)
                        {
                            // wrequest.ResendContentFactory = content.CopyToAsync;
                            Reflection.SetPrivateField(wrequest, "ResendContentFactory", new Func<System.IO.Stream, Task>(async (ms) => await content.CopyToAsync(ms)));
                        }

                        // this is required to ensure we start logging before
                        ((BugseeHttpWebRequest)wrequest).LogBegin();

                        using (var stream = await wrequest.GetRequestStreamAsync().ConfigureAwait(false))
                        {
                            await content.CopyToAsync(stream).ConfigureAwait(false);
                        }
                    }
                    else if (MethodHasBody(request.Method))
                    {
                        // Explicitly set this to make sure we're sending a "Content-Length: 0" header.
                        // This fixes the issue that's been reported on the forums:
                        // http://forums.xamarin.com/discussion/17770/length-required-error-in-http-post-since-latest-release
                        wrequest.ContentLength = 0;
                    }

                    wresponse = (BugseeHttpWebResponse)await wrequest.GetResponseAsync().ConfigureAwait(false);
                }
            }
            catch (WebException we)
            {
                if (we.Status != WebExceptionStatus.RequestCanceled)
                    throw new HttpRequestException("An error occurred while sending the request", we);
            }
            catch (System.IO.IOException ex)
            {
                throw new HttpRequestException("An error occurred while sending the request", ex);
            }

            if (cancellationToken.IsCancellationRequested)
            {
                var cancelled = new TaskCompletionSource<HttpResponseMessage>();
                cancelled.SetCanceled();
                return await cancelled.Task;
            }

            return CreateResponseMessage(wresponse!, request, cancellationToken);
        }

        public bool CheckCertificateRevocationList
        {
            get
            {
                throw new NotImplementedException();
            }
            set
            {
                throw new NotImplementedException();
            }
        }

        public X509CertificateCollection ClientCertificates
        {
            get
            {
                throw new NotImplementedException();
            }
        }

        public ICredentials DefaultProxyCredentials
        {
            get
            {
                throw new NotImplementedException();
            }
            set
            {
                throw new NotImplementedException();
            }
        }

        public int MaxConnectionsPerServer
        {
            get
            {
                throw new NotImplementedException();
            }
            set
            {
                throw new NotImplementedException();
            }
        }

        public int MaxResponseHeadersLength
        {
            get
            {
                throw new NotImplementedException();
            }
            set
            {
                throw new NotImplementedException();
            }
        }

        public IDictionary<string, object> Properties
        {
            get
            {
                throw new NotImplementedException();
            }
        }

        public Func<HttpRequestMessage, X509Certificate2, X509Chain, SslPolicyErrors, bool> ServerCertificateCustomValidationCallback
        {
            get
            {
                throw new NotImplementedException();
            }
            set
            {
                throw new NotImplementedException();
            }
        }

        public SslProtocols SslProtocols
        {
            get
            {
                throw new NotImplementedException();
            }
            set
            {
                throw new NotImplementedException();
            }
        }
    }
}
