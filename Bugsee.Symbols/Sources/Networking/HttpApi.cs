using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;

namespace BugseePlugin.Symbols.Networking
{
    internal sealed class HttpApi
    {
        private const int MaxRetries = 5;
        private const int GenericRequestTimeout = 60 * 60 * 1000; // 1 hour
        private const int PipeBufferSize = 81920;

        private static readonly HttpClient sharedClient = new HttpClient();


        private sealed class InternalMethods
        {
            internal static Exception Retry(Func<bool> action)
            {
                return Retry(action, null);
            }

            internal static Exception Retry(Func<bool> action, Action onException)
            {
                Exception lastException = null;

                for (int i = 0; i < MaxRetries; ++i)
                {
                    try
                    {
                        if (action())
                        {
                            break;
                        }
                    }
                    catch (Exception e)
                    {
                        lastException = e;

                        if (onException != null)
                        {
                            try
                            {
                                onException();
                            }
                            catch (Exception)
                            {
                            }
                        }
                    }
                }

                return lastException;
            }

            internal static async Task<Exception> RetryAsync(Func<Task<bool>> action)
            {
                Exception lastException = null;

                for (int i = 0; i < MaxRetries; ++i)
                {
                    try
                    {
                        if (await action())
                        {
                            break;
                        }
                    }
                    catch (Exception e)
                    {
                        lastException = e;
                    }
                }

                return lastException;
            }

            internal static HttpRequestMessage CreateApiRequest(string appToken, string requestBody)
            {
                var url = $"{Options.DefaultApiOrigin}/apps/{appToken}/symbols";
                var requestMessage = new HttpRequestMessage(HttpMethod.Post, url);
                var content = new StringContent(requestBody, Encoding.UTF8, "application/json");
                requestMessage.Content = content;
                return requestMessage;

                //var createUploadRequest = WebRequest.Create(url) as HttpWebRequest;
                //createUploadRequest.Timeout = GenericRequestTimeout;
                //createUploadRequest.ReadWriteTimeout = GenericRequestTimeout;
                //createUploadRequest.ContinueTimeout = GenericRequestTimeout;
                //createUploadRequest.Method = "POST";
                //createUploadRequest.ContentType = "application/json";
                //// createUploadRequest.ServerCertificateValidationCallback = (sender, certificate, chain, sslPolicyErrors) => true;

                //using (var writer = new StreamWriter(createUploadRequest.GetRequestStream()))
                //{
                //    writer.Write(requestBody);
                //}

                //return createUploadRequest;
            }

            internal static async Task<HttpResponseMessage> CreateApiResponse(HttpRequestMessage request)
            {
                try
                {
                    var response = await sharedClient.SendAsync(request, HttpCompletionOption.ResponseContentRead);
                    return response;
                }
                catch (Exception e)
                {
                    Runtime.LogWarning($"Failed to send request to '{request.RequestUri.ToString()}'\n{e.Message}\n{e.StackTrace}");
                    var inner = e.InnerException;
                    while (inner != null)
                    {
                        Runtime.LogWarning($"{inner.Message}\n{inner.StackTrace}");
                        inner = inner.InnerException;
                    }

                    throw e;
                }
            }
        }

        private static string ReadStreamStringContent(Stream stream)
        {
            string content = "";

            InternalMethods.Retry(() =>
            {
                using (var reader = new StreamReader(stream))
                {
                    content = reader.ReadToEnd();
                }

                return true;
            });

            return content;
        }

        private static HttpRequestMessage CreateApiRequest(string appToken, string requestBody)
        {
            HttpRequestMessage newRequest = null;

            var failureException = InternalMethods.Retry(() =>
            {
                newRequest = InternalMethods.CreateApiRequest(appToken, requestBody);

                return true;
            });

            if (failureException != null)
            {
                Runtime.Log($"Failed to create request for upload ticket. Exception follows:\n{failureException.Message}\n{failureException.StackTrace}");
            }

            return newRequest;
        }

        private static async Task<HttpResponseMessage> CreateApiResponse(HttpRequestMessage requestMessage)
        {
            HttpResponseMessage ticketResponse = null;

            var failureException = await InternalMethods.RetryAsync(async () =>
            {
                ticketResponse = await InternalMethods.CreateApiResponse(requestMessage);

                if (ticketResponse.StatusCode != HttpStatusCode.OK)
                {
                    // Unexpected response - retry
                    Runtime.Log($"Failed to get endpoint. Status code: {ticketResponse.StatusCode}");
                    return false;
                }

                return true;
            });

            if (failureException != null)
            {
                Runtime.Log($"Failed to obtain response for upload ticket. Exception follows:\n{failureException.Message}\n{failureException.StackTrace}");
            }

            return ticketResponse;
        }

        private static async Task<EndpointResult> ReadTicketResponse(HttpResponseMessage response)
        {
            EndpointResult responseObj = null;

            await InternalMethods.RetryAsync(async () =>
            {
                var responseString = await response.Content.ReadAsStringAsync();
                responseObj = Newtonsoft.Json.JsonConvert.DeserializeObject<EndpointResult>(responseString);
                return true;
            });

            // Check receieved data
            if (responseObj == null || responseObj.result == null || responseObj.result.endpoint == null || responseObj.result.endpoint.Length == 0)
            {
                if (responseObj.error != null)
                {
                    Runtime.Log($"Invalid or unexpected response received. Error: {responseObj.error}");
                }
                else
                {
                    Runtime.Log("Failed to read upload ticket response.");
                }

                responseObj = null;
            }

            return responseObj;
        }

        private static async Task<bool> UploadSymbolBundle(EndpointResult uploadTicket, string filePath)
        {
            var failureException = await InternalMethods.RetryAsync(async () =>
            {
                using (var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    Runtime.Log($"Starting symbol upload [Data size: {stream.Length} bytes]");

                    var uploadEndpoint = uploadTicket.result.endpoint;
                    using (var response = await sharedClient.PutAsync(uploadEndpoint, new StreamContent(stream)))
                    {
                        if (response.StatusCode != HttpStatusCode.OK)
                        {
                            // var uploadError = await uploadResponse.Res;
                            Runtime.Log($"Failed to upload symbol archive. Status code: {response.StatusCode}");
                            return false;
                        }
                    }

                    //var uploadRequest = WebRequest.Create(uploadEndpoint) as HttpWebRequest;
                    //uploadRequest.Timeout = GenericRequestTimeout;
                    //uploadRequest.ReadWriteTimeout = GenericRequestTimeout;
                    //uploadRequest.ContinueTimeout = GenericRequestTimeout;
                    //uploadRequest.Method = "PUT";

                    //var requestStream = uploadRequest.GetRequestStream();

                    //stream.CopyTo(requestStream);

                    //using (var uploadResponse = uploadRequest.GetResponse() as HttpWebResponse)
                    //{
                    //    // Check upload status
                    //    if (uploadResponse.StatusCode != System.Net.HttpStatusCode.OK)
                    //    {
                    //        // var uploadError = await uploadResponse.Res;
                    //        Runtime.Log($"Failed to upload symbol archive. Status code: {uploadResponse.StatusCode}");
                    //        uploadResponse.Close();
                    //        return false;
                    //    }

                    //    uploadResponse.Close();
                    //}

                    Runtime.Log("Symbol files were successfully uploaded.");
                    return true;
                }
            });

            if (failureException != null)
            {
                Runtime.Log($"Failed to create request for upload ticket. Exception follows:\n{failureException.Message}\n{failureException.StackTrace}");
                return false;
            }

            return true;
        }

        public static async Task<bool> UploadSymbolsAsync(string endPoint, string appToken, string zipFilePath, string requestBody) // string json
        {
            // Step 1: Obtain upload endpoint
            var ticketRequest = CreateApiRequest(appToken, requestBody);
            if (ticketRequest == null)
            {
                return false;
            }

            EndpointResult uploadTicket = null;

            using (var ticketResponse = await CreateApiResponse(ticketRequest))
            {
                if (ticketResponse == null)
                {
                    return false;
                }

                uploadTicket = await ReadTicketResponse(ticketResponse);

                //ticketResponse.Close();
            }

            if (uploadTicket == null)
            {
                return false;
            }

            return await UploadSymbolBundle(uploadTicket, zipFilePath);
        }

        public static async Task<bool> UploadSymbolsAsync(string appToken, string zipFilePath, string requestBody)
        {
            return await UploadSymbolsAsync(Options.DefaultApiOrigin, appToken, zipFilePath, requestBody);
        }

        public static bool UploadSymbols(string appToken, string zipFilePath, string requestBody)
        {
            var task = UploadSymbolsAsync(Options.DefaultApiOrigin, appToken, zipFilePath, requestBody);
            task.Wait();

            if (task.Exception != null) {
                throw task.Exception;
            }

            return task.Result;
        }
    }
}
