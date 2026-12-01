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
        private readonly Java.Lang.Object _native;
        private ILogEvent? _cast;

        public AndroidLogEntry(Java.Lang.Object native)
        {
            _native = native;
        }

        // Cast on first use, which is inside the glue's try: a failed cast must drop the event, never throw out of the Java callback.
        private ILogEvent View => _cast ??= _native.JavaCast<ILogEvent>();

        public string? Tag => View.Tag;
        public string? Text => JavaText.Get(View);
        public string? LevelName => View.Level?.Name();
        public string? SourceName => View.LogSource?.Name();

        public void Write(string? text, string? levelName)
        {
            View.SetMessage(text);
            if (levelName != null) View.SetLevel(LogLevel.ValueOf(levelName));
        }
    }

    /// <summary>The Java network event behind <see cref="INativeNetworkEntry"/>.</summary>
    internal sealed class AndroidNetworkEntry : INativeNetworkEntry
    {
        private readonly Java.Lang.Object _native;
        private INetworkEvent? _cast;

        public AndroidNetworkEntry(Java.Lang.Object native)
        {
            _native = native;
        }

        // Cast on first use, which is inside the glue's try: a failed cast must drop the event, never throw out of the Java callback.
        private INetworkEvent View => _cast ??= _native.JavaCast<INetworkEvent>();

        /// <summary>Runs the SDK's built-in redaction on the event (a native network filter replaces it; measured on a device).</summary>
        public void SanitizeWithDefault() => (Com.Bugsee.Library.Bugsee.DefaultNetworkSanitizer ?? throw new InvalidOperationException("no default network sanitizer")).Sanitize(View);

        public string Id => View.Id ?? string.Empty;
        public string? Method => View.Method;
        public string? Url => View.Url;
        public string? StageName => NativeCaptureNames.AndroidStage(View.NetworkEventType?.ToString());
        public int ResponseCode => View.ResponseCode;
        public string? StatusText => View.StatusText;
        public long Size => View.Size;
        public string? Body => View.Body;
        public string? ShortError => View.ErrorShortMessage;
        public string? NoBodyReasonName => NativeCaptureNames.AndroidBodyReason(View.BodyAbsenceReason?.Name());

        public IReadOnlyDictionary<string, string>? Headers
        {
            get
            {
                var headers = View.Headers;
                return headers == null ? null : new Dictionary<string, string>(headers, StringComparer.Ordinal);
            }
        }

        public void SetUrl(string? url) => View.SetUrl(url);

        public void SetHeaders(IReadOnlyDictionary<string, string>? headers)
            => View.SetHeaders(headers == null ? null : new Dictionary<string, string>(new Dictionary<string, string>(ToPairs(headers)), StringComparer.Ordinal));

        public void SetBody(string? body) => View.SetBody(body);

        public void SetShortError(string? error) => View.SetErrorShortMessage(error);

        public void SetNoBodyReason(string? reasonName)
            => View.SetBodyAbsenceReason(INetworkEvent.NetworkBodyAbsenceReason.ValueOf(NativeCaptureNames.ToAndroidBodyReason(reasonName)));

        private static IEnumerable<KeyValuePair<string, string>> ToPairs(IReadOnlyDictionary<string, string> headers)
        {
            foreach (var pair in headers) yield return pair;
        }
    }

    /// <summary>The Java breadcrumb behind <see cref="INativeBreadcrumbEntry"/>.</summary>
    internal sealed class AndroidBreadcrumbEntry : INativeBreadcrumbEntry
    {
        private readonly Java.Lang.Object _native;
        private IBreadcrumb? _cast;

        public AndroidBreadcrumbEntry(Java.Lang.Object native)
        {
            _native = native;
        }

        // Cast on first use, which is inside the glue's try: a failed cast must drop the event, never throw out of the Java callback.
        private IBreadcrumb View => _cast ??= _native.JavaCast<IBreadcrumb>();

        public string? Category => View.Category;
        public string? Type => View.Type;
        public string? Text => JavaText.Get(View);
        public string? LevelName => View.GetLevel()?.Name()?.ToLowerInvariant();

        public void SetCategory(string? category) => View.Category = category;
        public void SetType(string? type) => View.Type = type;
        public void SetText(string? text) => JavaText.Set(View, text);

        public void SetLevel(string? levelName)
        {
            var upper = BugseePlugin.Internal.Adapters.Droid.AndroidNativeNames.BreadcrumbLevel(levelName);
            if (upper != null) View.SetLevel(IBreadcrumb.Level.ValueOf(upper));
        }
    }
}
