using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Bugsee.Build.Safety;

namespace Bugsee.Build.Upload;

/// <summary>
/// Multipart upload over an injected <see cref="HttpMessageHandler"/> (tests pass a fake; nothing here opens a socket
/// by itself). The credential goes only into the header named by the contract: never the URL, a form field or a log.
/// The response body is never read, so a server that echoes the request cannot put the token into a message.
/// Redirects must be disabled by whoever builds the handler (<see cref="HttpTransportFactory"/> does): a custom
/// credential header is not stripped on redirect by .NET, so following one would send the token elsewhere; a 3xx is
/// reported as a permanent failure.
/// </summary>
internal sealed class HttpUploadTransport : IUploadTransport
{
    private readonly HttpClient _client;
    private readonly Uri _endpoint;
    private readonly Secret _token;
    private readonly HttpContract _contract;
    private readonly TimeProvider _time;

    public HttpUploadTransport(HttpMessageHandler handler, Uri endpoint, Secret token, HttpContract contract, TimeProvider? time = null)
    {
        _client = new HttpClient(handler, disposeHandler: false) { Timeout = Timeout.InfiniteTimeSpan };
        _endpoint = endpoint;
        _token = token;
        _contract = contract;
        _time = time ?? TimeProvider.System;
    }

    public static string BuildUrl(Uri endpoint, string route)
    {
        var prefix = endpoint.AbsolutePath.TrimEnd('/');
        return endpoint.GetLeftPart(UriPartial.Authority) + prefix + (route.StartsWith('/') ? route : "/" + route);
    }

    public async Task<AttemptResult> AttemptAsync(UploadItem item, CancellationToken ct)
    {
        if (item.IsDirectory)
        {
            return new AttemptResult(AttemptKind.ContractOpen, null, null, "a directory (a dSYM bundle) needs an archive format that is not specified");
        }

        FileStream file;
        try
        {
            file = new FileStream(item.Path, FileMode.Open, FileAccess.Read, FileShare.Read);
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
            return new AttemptResult(AttemptKind.FileError, null, null, SafeText.Describe("Opening the file", e));
        }

        using (file)
        {
            using var form = new MultipartFormDataContent();
            form.Add(new StreamContent(file), _contract.FileField, item.Name);
            if (_contract.TypeField != null && item.CliType != null)
            {
                form.Add(new StringContent(item.CliType), _contract.TypeField);
            }
            if (_contract.DebugIdField != null && item.DebugId != null)
            {
                form.Add(new StringContent(item.DebugId), _contract.DebugIdField);
            }

            using var request = new HttpRequestMessage(HttpMethod.Post, BuildUrl(_endpoint, _contract.Route)) { Content = form };
            var value = string.IsNullOrEmpty(_contract.TokenScheme) ? _token.Reveal() : _contract.TokenScheme + " " + _token.Reveal();
            request.Headers.TryAddWithoutValidation(_contract.TokenHeader, value);

            HttpResponseMessage response;
            try
            {
                response = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
            }
            catch (HttpRequestException e)
            {
                return new AttemptResult(AttemptKind.Transient, null, null, SafeText.Describe("Sending the request", e));
            }

            using (response)
            {
                return Classify(response);
            }
        }
    }

    private AttemptResult Classify(HttpResponseMessage response)
    {
        var status = (int)response.StatusCode;
        if (status >= 200 && status < 300)
        {
            return AttemptResult.Ok(status);
        }
        var text = "the server answered HTTP " + status.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (status == 401 || status == 403)
        {
            return new AttemptResult(AttemptKind.Auth, status, null, text);
        }
        if (status == 413)
        {
            return new AttemptResult(AttemptKind.TooLarge, status, null, text);
        }
        if (RetryPolicy.IsTransientStatus(status))
        {
            return new AttemptResult(AttemptKind.Transient, status, ReadRetryAfter(response), text);
        }
        if (status >= 300 && status < 400)
        {
            return new AttemptResult(AttemptKind.Permanent, status, null, text + " (redirects are not followed)");
        }
        return new AttemptResult(AttemptKind.Permanent, status, null, text);
    }

    private TimeSpan? ReadRetryAfter(HttpResponseMessage response)
    {
        var ra = response.Headers.RetryAfter;
        if (ra == null)
        {
            return null;
        }
        if (ra.Delta is { } delta)
        {
            return delta;
        }
        if (ra.Date is { } date)
        {
            var wait = date - _time.GetUtcNow();
            return wait > TimeSpan.Zero ? wait : TimeSpan.Zero;
        }
        return null;
    }
}

internal static class HttpTransportFactory
{
    /// <summary>The production handler: no redirects, no cookies, no ambient credentials.</summary>
    public static HttpMessageHandler CreateHandler() =>
        new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false, UseProxy = true, Credentials = null };
}
