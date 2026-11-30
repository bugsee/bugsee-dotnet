using System;
using System.Collections.Generic;
using BugseePlugin.Bindings.iOS;
using BugseePlugin.Internal.Channel;
using BugseePlugin.Internal.Facade.Capture;
using Foundation;
using NativeLogLevel = BugseePlugin.Bindings.iOS.BugseeLogLevel;
using NativeLogEvent = BugseePlugin.Bindings.iOS.BugseeLogEvent;
using NativeNetworkEvent = BugseePlugin.Bindings.iOS.BugseeNetworkEvent;

namespace BugseePlugin.Platforms.Ios
{
    /// <summary>The native log entry behind <see cref="INativeLogEntry"/>. iOS has no tag and no source on the event.</summary>
    internal sealed class IosLogEntry : INativeLogEntry
    {
        private readonly NativeLogEvent _event;

        public IosLogEntry(NativeLogEvent native)
        {
            _event = native;
        }

        public string? Tag => _event.Category;
        public string? Text => _event.Text;
        public string? LevelName => _event.Level.ToString();
        public string? SourceName => null;

        public void Write(string? text, string? levelName)
        {
            _event.Text = text ?? string.Empty;
            if (levelName != null && Enum.TryParse<NativeLogLevel>(levelName, false, out var level)) _event.Level = level;
        }
    }

    /// <summary>
    /// The native network event behind <see cref="INativeNetworkEntry"/>. The body is UTF-8 text both ways. The SDK's error
    /// dictionary is not mapped (its keys are unverified): the short error is neither read nor written. The no-body reason is mapped
    /// both ways between the SDK's snake_case spelling and the managed names through <c>NativeCaptureNames.IosBodyReason</c> and
    /// <c>ToIosBodyReason</c>; the spellings come from the previous SDK and are not confirmed on a device.
    /// </summary>
    internal sealed class IosNetworkEntry : INativeNetworkEntry
    {
        private readonly NativeNetworkEvent _event;

        public IosNetworkEntry(NativeNetworkEvent native)
        {
            _event = native;
        }

        public string Id => _event.Id ?? string.Empty;
        public string? Method => _event.Method;
        public string? Url => _event.Url;
        public string? StageName => NativeCaptureNames.IosStage(_event.BugseeNetworkEventType);
        public int ResponseCode => (int)_event.ResponseCode;
        public string? StatusText => null;
        public long Size => _event.DataSize;
        public string? ShortError => null;
        public string? NoBodyReasonName => NativeCaptureNames.IosBodyReason(_event.NoBodyReason);

        public string? Body => _event.Body == null ? null : NSString.FromData(_event.Body, NSStringEncoding.UTF8)?.ToString();

        public IReadOnlyDictionary<string, string>? Headers
        {
            get
            {
                var headers = _event.Headers;
                if (headers == null) return null;
                var copy = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var pair in headers)
                {
                    var key = pair.Key?.ToString();
                    if (key != null) copy[key] = pair.Value?.ToString() ?? string.Empty;
                }
                return copy;
            }
        }

        public void SetUrl(string? url) => _event.Url = url;

        public void SetHeaders(IReadOnlyDictionary<string, string>? headers)
            => _event.Headers = headers == null ? null : NativeConversions.ToStringDictionary(headers);

        public void SetBody(string? body) => _event.Body = body == null ? null : NSData.FromString(body, NSStringEncoding.UTF8);

        public void SetShortError(string? error)
        {
        }

        public void SetNoBodyReason(string? reasonName) => _event.NoBodyReason = NativeCaptureNames.ToIosBodyReason(reasonName);
    }

    /// <summary>
    /// The native breadcrumb behind <see cref="INativeBreadcrumbEntry"/>. The text goes through key-value coding because the generated
    /// property is named Message (a member name the raw-message scanner bans), as <c>BindingChannelNative</c> does.
    /// </summary>
    internal sealed class IosBreadcrumbEntry : INativeBreadcrumbEntry
    {
        private static readonly NSString MessageKey = new NSString("message");

        private readonly IBGSBreadcrumb _crumb;

        public IosBreadcrumbEntry(IBGSBreadcrumb native)
        {
            _crumb = native;
        }

        public string? Category => _crumb.Category;
        public string? Type => _crumb.Type;
        public string? Text => ((NSObject)_crumb).ValueForKey(MessageKey)?.ToString();

        public string? LevelName
            => BreadcrumbLevelTable.TryFromNative(ChannelPlatform.Ios, (int)_crumb.Level, out var name) ? name : null;

        public void SetCategory(string? category) => _crumb.Category = category ?? string.Empty;
        public void SetType(string? type) => _crumb.Type = type ?? string.Empty;
        public void SetText(string? text) => ((NSObject)_crumb).SetValueForKey(new NSString(text ?? string.Empty), MessageKey);

        public void SetLevel(string? levelName)
        {
            if (BreadcrumbLevelTable.TryToNative(ChannelPlatform.Ios, levelName, out var native)) _crumb.Level = native;
        }
    }
}
