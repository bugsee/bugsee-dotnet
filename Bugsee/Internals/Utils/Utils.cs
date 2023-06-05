using System;
using System.Collections.Generic;
using System.Reflection;
using System.Linq;
using System.IO;
using System.IO.Compression;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Net;
using System.Collections.Specialized;
using System.Net.Http.Headers;
using System.Text.Json;

namespace BugseePlugin.Internals
{
    internal partial class Utils
    {
        private static readonly DateTime epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        private static string buildUuid = "";

        internal const string HEADER_CONTENT_TYPE = "Content-Type";

        // TODO: think on checking these also (for supported content-types)
        internal static readonly string[] ALTERNATE_TEXT_MIME_TYPES = new string[] {
            "application/atom+xml",
            "application/javascript",
            "application/x-javascript",
            "application/xhtml+xml"
        };

#if DEBUG
        internal static readonly int MAX_BODY_LENGTH = 20 * 1024;
        internal static readonly int MAX_BODY_SETTABLE_LENGTH = 1024 * 1024;
#else
        internal static readonly int MAX_BODY_LENGTH = 5 * 1024;
        internal static readonly int MAX_BODY_SETTABLE_LENGTH = 1024 * 1024;
#endif

        internal const int DEFAULT_INTERNAL_BUFFER_SIZE = 16 * 1024;

        private static readonly string[] frameworkPublicKeys = new string[] {
            "b77a5c561934e089",
            "31bf3856ad364e35",
            "b03f5f7f11d50a3a",
            "89845dcd8080cc91",
            "84e04ff9cfb79065",
            "7cec85d7bea7798e",
            "0738eb9f132ed756"

            // TODO: Add more system PublicKeyToken(s)
        };

        public static bool IsDebug
        {
            get
            {
#if DEBUG
                return true;
#else
            return false;
#endif
            }
        }

        public static byte[]? DecodeGzipBytes(byte[] bytes)
        {
            if (bytes == null)
            {
                return null;
            }

            try
            {
                using (var bodyDataStream = new MemoryStream(bytes))
                using (var zipStream = new GZipStream(bodyDataStream, CompressionMode.Decompress))
                using (var resultStream = new MemoryStream())
                {
                    zipStream.CopyTo(resultStream);
                    return resultStream.ToArray();
                }
            }
            catch (Exception)
            {
                return bytes;
            }
        }

        public static byte[]? DecodeDeflateBytes(byte[]? bytes)
        {
            if (bytes == null)
            {
                return null;
            }

            int offset = 0;
            int size = bytes.Length;

            if (size < 2)
            {
                // this is a too small buffer for decompression. Exit.
                return bytes;
            }

            /*
             * By default the first two bytes in input stream are the RFC 1950 magic bytes 78 9c.
             * The System.IO.Compression.DeflateStream expects a raw RFC 1951 stream that has
             * these two bytes omitted. So, set the offset accordingly.
             */
            if (bytes[0] == 0x78 && bytes[1] == 0x9c)
            {
                offset = 2;
                size -= 2;
            }

            try
            {
                using (var bodyDataStream = new MemoryStream(bytes, offset, size))
                using (var resultStream = new MemoryStream())
                {
                    using (var deflateStream = new DeflateStream(bodyDataStream, CompressionMode.Decompress))
                    {
                        deflateStream.CopyTo(resultStream);
                    }

                    return resultStream.ToArray();
                }
            }
            catch (Exception)
            {
                return bytes;
            }
        }

        public static byte[]? DecodeCompressedBytes(byte[]? encodedBytes, string? encoding)
        {
            if (encodedBytes != null)
            {
                switch (encoding)
                {
                    case "gzip":
                        return DecodeGzipBytes(encodedBytes);

                    case "deflate":
                        return DecodeDeflateBytes(encodedBytes);
                }
            }

            return encodedBytes;
        }

        public static BugseeIssueType ParseIssueType(string issueType)
        {
            if (string.IsNullOrEmpty(issueType))
            {
                return BugseeIssueType.Bug;
            }

            switch (issueType.ToLower())
            {
                case "error":
                    return BugseeIssueType.Error;

                case "crash":
                    return BugseeIssueType.Crash;

                default:
                    return BugseeIssueType.Bug;
            }
        }

        public static BugseeNetworkEventType ParseNetworkType(string? networkType)
        {
            if (networkType != null)
            {
                switch (networkType)
                {
                    case "before":
                        return BugseeNetworkEventType.Before;

                    case "complete":
                        return BugseeNetworkEventType.Complete;

                    case "error":
                        return BugseeNetworkEventType.Error;

                    case "cancel":
                        return BugseeNetworkEventType.Cancel;

                    default:
                        break;
                }
            }

            return BugseeNetworkEventType.Before;
        }

        public static string SerializeNetworkType(BugseeNetworkEventType? networkEventType)
        {
            if (networkEventType != null)
            {
                switch (networkEventType)
                {
                    case BugseeNetworkEventType.Before:
                        return "before";

                    case BugseeNetworkEventType.Complete:
                        return "complete";

                    case BugseeNetworkEventType.Cancel:
                        return "cancel";

                    case BugseeNetworkEventType.Error:
                        return "error";

                    default:
                        return "before";
                }
            }

            return "before";
        }

        public static BugseeNetworkEventNoBodyReason ParseNoBodyReason(string? reason)
        {
            if (reason != null)
            {
                switch (reason)
                {
                    case "no_content_type":
                        return BugseeNetworkEventNoBodyReason.NoContentType;

                    case "size_too_large":
                        return BugseeNetworkEventNoBodyReason.SizeTooLarge;

                    case "unsupported_content_type":
                        return BugseeNetworkEventNoBodyReason.UnsupportedContentType;

                    case "cant_read_data":
                        return BugseeNetworkEventNoBodyReason.CantReadData;
                }
            }

            return BugseeNetworkEventNoBodyReason.None;
        }

        public static string? SerializeNoBodyReason(BugseeNetworkEventNoBodyReason? reason)
        {
            if (reason != null)
            {
                switch (reason)
                {
                    case BugseeNetworkEventNoBodyReason.SizeTooLarge:
                        return "size_too_large";

                    case BugseeNetworkEventNoBodyReason.UnsupportedContentType:
                        return "unsupported_content_type";

                    case BugseeNetworkEventNoBodyReason.NoContentType:
                        return "no_content_type";

                    case BugseeNetworkEventNoBodyReason.CantReadData:
                        return "cant_read_data";
                }
            }

            return null;
        }

        internal static IDictionary<K, V> MergeDictionaries<K, V>(IDictionary<K, V> dict1, IDictionary<K, V>? dict2)
        {
            if (dict2 != null)
            {
                foreach (KeyValuePair<K, V> kvp in dict2)
                {
                    dict1.Add(kvp.Key, kvp.Value);
                }
            }

            return dict1;
        }

        internal static bool ToBoolean(object? val)
        {
            if (val == null)
            {
                return false;
            }

            if (val is bool)
            {
                return (bool)val;
            }

            if (val is string)
            {
                var strVal = (string)val;

                return string.IsNullOrEmpty(strVal) || (strVal == "false");
            }

            if (ulong.TryParse(val.ToString(), out ulong parsedNum))
            {
                return parsedNum != 0UL;
            }

            return true;
        }

        internal static bool IsOfType<T>(object? val)
        {
            if (val == null)
            {
                // We don't know the type
                return false;
            }

            return val is T;
        }

        internal static bool IsSystemAssembly(Assembly? assembly)
        {
            if (assembly == null)
                return false;

            var fullName = assembly?.FullName ?? "";

            return frameworkPublicKeys.Any((string arg) => fullName.Contains(arg));
        }

        internal static bool IsSystemMethod(MethodBase? method)
        {
            return method != null
                ? IsSystemAssembly(method.Module.Assembly)
                : false;
        }

        internal static bool IsSystemType(Type? type)
        {
            return type != null
                ? IsSystemAssembly(type.Module.Assembly)
                : false;
        }

        internal static bool IsSystemPublicKeyToken(byte[]? pk)
        {
            if (pk != null && pk.Length > 0)
            {
                return frameworkPublicKeys.Contains(String.Concat(pk.Select(i => i.ToString("x2"))));
            }

            return false;
        }

        internal static string? SerializeToString<T>(T dict)
        {
            try
            {
                return System.Text.Json.JsonSerializer.Serialize(dict, new JsonSerializerOptions
                {
                    IncludeFields = true
                });
            }
            catch (Exception)
            {
                return null;
            }

            // return Newtonsoft.Json.JsonConvert.SerializeObject(dict);
        }

        internal static bool IsSupportedMediaType(string? contentType)
        {
            if (contentType == null)
            {
                return false;
            }

            string normalizedContentType = contentType = contentType.ToLowerInvariant();
            var contentTypeParts = normalizedContentType.Split(new char[] { '/' });

            if (normalizedContentType.StartsWith("text", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (contentTypeParts.Length < 2)
            {
                return false;
            }

            string subtype = contentTypeParts[1];

            if (subtype.Contains("json") || subtype.Contains("xml"))
            {
                return true;
            }

            return false;
        }

        // Taken from okhttp implementation.
        internal static bool IsResponseSuccessful(int responseCode)
        {
            return (responseCode >= 100 && responseCode < 300);
        }

        internal static bool IsResponseRedirect(int responseCode)
        {
            return (responseCode >= 300 && responseCode < 400);
        }

        internal static bool IsResponseNormal(int responseCode)
        {
            return IsResponseSuccessful(responseCode) || IsResponseRedirect(responseCode);
        }

        internal static bool IsTaskCanceled(Exception ex)
        {
            return ((ex as WebException) != null && ex.Message.ToLowerInvariant().Contains("aborted"));
        }

        internal static IDictionary<string, string?> NameValueCollectionToDictionary(NameValueCollection nvc, StringComparer comparer)
        {
            var result = new Dictionary<string, string?>(nvc.Count, comparer);

            foreach (string item in nvc.Keys)
            {
                result.Add(item, nvc[item]);
            }

            return result;
        }

        internal static IDictionary<string, string> NameValueCollectionToDictionaryWithoutNulls(NameValueCollection nvc, StringComparer comparer)
        {
            var result = new Dictionary<string, string>(nvc.Count, comparer);

            foreach (string item in nvc.Keys)
            {
                var value = nvc[item];
                if (value != null)
                    result.Add(item, value);
            }

            return result;
        }

        public static string GetBuildUuid()
        {
            if (string.IsNullOrEmpty(buildUuid))
            {
                var assembly = System.Reflection.Assembly.GetEntryAssembly();
                if (assembly != null)
                {
                    var mainModule = assembly.ManifestModule;
                    if (mainModule != null)
                    {
                        buildUuid = mainModule.ModuleVersionId.ToString();
                    }
                }
            }

            return buildUuid ?? "";
        }
    }
}
