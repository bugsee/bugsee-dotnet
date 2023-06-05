using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;

namespace BugseePlugin.Internals.Net
{
    internal sealed class HttpUtils
    {
        internal static string GetSingleHeaderString(string key, IEnumerable<string> values)
        {
            if (string.IsNullOrEmpty(key))
            {
                return "";
            }

            // TODO: Do we need to handle failures here?
            var result = Reflection.InvokePrivateMethod(typeof(HttpRequestHeaders), "GetSingleHeaderString", key, values) as string;

            if (string.IsNullOrEmpty(result))
            {
                return string.Join(" ", values);
            }

            return result ?? "";
        }

        internal static HttpHeaderKind GetKnownHeaderKind(string key)
        {
            var headerKindValueObject = Reflection.InvokePrivateMethod(typeof(HttpHeaders), "GetKnownHeaderKind", key);
            return headerKindValueObject != null ? (HttpHeaderKind)headerKindValueObject : HttpHeaderKind.None;
        }

        internal static string GetHeaderValue(HttpHeaders headers, string name)
        {
            if (headers == null)
            {
                return "";
            }

            var contentTypeHeader = headers.SingleOrDefault(r => string.Compare(r.Key, name, true) == 0);

            if (string.IsNullOrEmpty(contentTypeHeader.Key))
            {
                return "";
            }

            var result = GetSingleHeaderString(contentTypeHeader.Key, contentTypeHeader.Value);

            if (string.IsNullOrEmpty(result))
            {
                return string.Join(" ", contentTypeHeader.Value);
            }

            return result ?? "";
        }

        private static IDictionary<string, string> GetHeadersInternal(HttpHeaders? headers, HttpContent? content)
        {
            var resultDictionary = new Dictionary<string, string>();

            if (headers != null)
            {
                try
                {
                    foreach (var sourceHeader in headers)
                    {
                        if (sourceHeader.Value == null)
                        {
                            continue;
                        }

                        resultDictionary.Add(sourceHeader.Key, GetSingleHeaderString(sourceHeader.Key, sourceHeader.Value));
                    }
                }
                catch { }
            }

            try
            {
                if (content?.Headers != null)
                {
                    foreach (var sourceHeader in content.Headers)
                    {
                        resultDictionary[sourceHeader.Key] = GetSingleHeaderString(sourceHeader.Key, sourceHeader.Value);
                    }
                }
            }
            catch { }

            return resultDictionary;
        }

        internal static IDictionary<string, string> GetHeadersDictionary(HttpRequestMessage? request)
        {
            return GetHeadersInternal(request?.Headers, request?.Content);
        }

        internal static IDictionary<string, string> GetHeadersDictionary(HttpResponseMessage? response)
        {
            return GetHeadersInternal(response?.Headers, response?.Content);
        }

        internal static IDictionary<string, string> HttpHeadersToDictionary(HttpHeaders headers, StringComparer comparer)
        {
            var result = new Dictionary<string, string>(comparer);

            foreach (var header in headers)
            {
                result.Add(header.Key, string.Join("\n", header.Value));
            }

            return result;
        }
    }
}
