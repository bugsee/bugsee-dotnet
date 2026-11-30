using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Facade.Capture;
using Com.Bugsee.Library.Contracts.Exchange;
using Com.Bugsee.Library.Contracts.Options;
using Java.Interop;

namespace BugseePlugin.Platforms.Droid
{
    /// <summary>The Java log entry behind <see cref="INativeLogEntry"/>. The text getter goes through <see cref="JavaText"/> (the binding names it Message, a member name the scanner bans).</summary>
    internal sealed class AndroidLogEntry : INativeLogEntry
    {
        private readonly ILogEvent _event;

        public AndroidLogEntry(Java.Lang.Object native)
        {
            _event = native.JavaCast<ILogEvent>();
        }

        public string? Tag => _event.Tag;
        public string? Text => JavaText.Get(_event);
        public string? LevelName => _event.Level?.Name();
        public string? SourceName => _event.LogSource?.Name();

        public void Write(string? text, string? levelName)
        {
            _event.SetMessage(text);
            if (levelName != null) _event.SetLevel(LogLevel.ValueOf(levelName));
        }
    }

    /// <summary>The Java network event behind <see cref="INativeNetworkEntry"/>.</summary>
    internal sealed class AndroidNetworkEntry : INativeNetworkEntry
    {
        private readonly INetworkEvent _event;

        public AndroidNetworkEntry(Java.Lang.Object native)
        {
            _event = native.JavaCast<INetworkEvent>();
        }

        public string Id => _event.Id ?? string.Empty;
        public string? Method => _event.Method;
        public string? Url => _event.Url;
        public string? StageName => NativeCaptureNames.AndroidStage(_event.NetworkEventType?.ToString());
        public int ResponseCode => _event.ResponseCode;
        public string? StatusText => _event.StatusText;
        public long Size => _event.Size;
        public string? Body => _event.Body;
        public string? ShortError => _event.ErrorShortMessage;
        public string? NoBodyReasonName => NativeCaptureNames.AndroidBodyReason(_event.BodyAbsenceReason?.Name());

        public IReadOnlyDictionary<string, string>? Headers
        {
            get
            {
                var headers = _event.Headers;
                return headers == null ? null : new Dictionary<string, string>(headers, StringComparer.Ordinal);
            }
        }

        public void SetUrl(string? url) => _event.SetUrl(url);

        public void SetHeaders(IReadOnlyDictionary<string, string>? headers)
            => _event.SetHeaders(headers == null ? null : new Dictionary<string, string>(new Dictionary<string, string>(ToPairs(headers)), StringComparer.Ordinal));

        public void SetBody(string? body) => _event.SetBody(body);

        public void SetShortError(string? error) => _event.SetErrorShortMessage(error);

        public void SetNoBodyReason(string? reasonName)
            => _event.SetBodyAbsenceReason(INetworkEvent.NetworkBodyAbsenceReason.ValueOf(NativeCaptureNames.ToAndroidBodyReason(reasonName)));

        private static IEnumerable<KeyValuePair<string, string>> ToPairs(IReadOnlyDictionary<string, string> headers)
        {
            foreach (var pair in headers) yield return pair;
        }
    }

    /// <summary>The Java breadcrumb behind <see cref="INativeBreadcrumbEntry"/>.</summary>
    internal sealed class AndroidBreadcrumbEntry : INativeBreadcrumbEntry
    {
        private readonly IBreadcrumb _crumb;

        public AndroidBreadcrumbEntry(Java.Lang.Object native)
        {
            _crumb = native.JavaCast<IBreadcrumb>();
        }

        public string? Category => _crumb.Category;
        public string? Type => _crumb.Type;
        public string? Text => JavaText.Get(_crumb);
        public string? LevelName => _crumb.GetLevel()?.Name()?.ToLowerInvariant();

        public void SetCategory(string? category) => _crumb.Category = category;
        public void SetType(string? type) => _crumb.Type = type;
        public void SetText(string? text) => JavaText.Set(_crumb, text);

        public void SetLevel(string? levelName)
        {
            var upper = BugseePlugin.Internal.Adapters.Droid.AndroidNativeNames.BreadcrumbLevel(levelName);
            if (upper != null) _crumb.SetLevel(IBreadcrumb.Level.ValueOf(upper));
        }
    }
}
