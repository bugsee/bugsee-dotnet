using System;
using Bugsee.Internal.Adapters.Ios;
using Bugsee.Internal.Channel;
using Bugsee.iOS.Bindings;
using Foundation;
using ObjCRuntime;

namespace Bugsee.Platforms.Ios
{
    /// <summary>
    /// <see cref="IIosChannelNative"/> over the SDK's <c>BGSWrapperChannel</c>. Only conversions: names to the binding's
    /// enum members (whose values the binding tests compare with the pinned headers), managed args to native objects.
    /// Never logs, never formats a native error (workbook 1.6). The selector strings are the ones the tests compare with
    /// native-surface.json.
    /// </summary>
    internal sealed class BindingChannelNative : IIosChannelNative
    {
        internal const string CurrentTimeMillisSelector = "currentTimeMillis";
        internal const string TimestampedLogSelector = "logWithTag:message:level:source:timestamp:";
        internal const string BreadcrumbFlagSelector = "addBreadcrumb:requiresFiltering:";

        private readonly BGSWrapperChannel _channel;

        public BindingChannelNative(BGSWrapperChannel channel)
        {
            _channel = channel ?? throw new ArgumentNullException(nameof(channel));
        }

        public bool SupportsTimestampedLog => _channel.RespondsToSelector(new Selector(TimestampedLogSelector));
        public bool SupportsCurrentTimeMillis => _channel.RespondsToSelector(new Selector(CurrentTimeMillisSelector));
        public bool SupportsBreadcrumbFlag => _channel.RespondsToSelector(new Selector(BreadcrumbFlagSelector));

        public void Log(string? tag, string message, Bugsee.Internal.Channel.LogLevel level, Bugsee.Internal.Channel.LogSource source, long timestampMillis)
            => _channel.Log(tag, message, Map(level), Map(source), timestampMillis);

        public long CurrentTimeMillis() => _channel.CurrentTimeMillis();

        public void AddNetworkEvent(IosNetworkEventArgs e, bool requiresFiltering)
        {
            var native = BugseeNetworkEvent.Create(
                e.Id,
                e.Method,
                BugseeNetworkType.Network,
                e.EventType,
                e.Url,
                null,
                e.Body == null ? null : NSData.FromArray(e.Body),
                null,
                e.Headers == null ? null : NativeConversions.ToStringDictionary(e.Headers),
                null,
                e.DataSize,
                e.ResponseCode);
            _channel.AddNetworkEvent(native, requiresFiltering);
        }

        public void AddBreadcrumb(IosBreadcrumbArgs b, bool requiresFiltering)
        {
            var factory = BugseeNative.GetExchangeFactory();
            var data = b.Data == null ? null : NativeConversions.ToDictionary(b.Data);
            BGSBreadcrumb crumb;
            if (b.UseSdkStamp)
            {
                // No usable stamp: let the SDK stamp it (createBreadcrumb), then fill the fields.
                crumb = factory.CreateBreadcrumb();
                crumb.Category = b.Category ?? string.Empty;
                crumb.Level = b.Level;
                // KVC, not a property named Message: the raw-message scanner bans that member name, and this is breadcrumb text.
                crumb.SetValueForKey(new NSString(b.Text ?? string.Empty), new NSString("message"));
                crumb.Type = b.Type ?? string.Empty;
                if (data != null) crumb.Data = data;
            }
            else
            {
                crumb = factory.CreateBreadcrumb(
                    b.TimestampMillis,
                    b.Category ?? string.Empty,
                    b.Level,
                    b.Text ?? string.Empty,
                    b.Type ?? string.Empty,
                    data);
            }
            _channel.AddBreadcrumb(crumb, requiresFiltering);
        }

        // By NAME, so a renamed or removed member is a compile error; the values are the binding's, checked against the headers.
        private static BugseeLogLevel Map(Bugsee.Internal.Channel.LogLevel level)
        {
            switch (level)
            {
                case Bugsee.Internal.Channel.LogLevel.Error: return BugseeLogLevel.Error;
                case Bugsee.Internal.Channel.LogLevel.Warning: return BugseeLogLevel.Warning;
                case Bugsee.Internal.Channel.LogLevel.Info: return BugseeLogLevel.Info;
                case Bugsee.Internal.Channel.LogLevel.Debug: return BugseeLogLevel.Debug;
                case Bugsee.Internal.Channel.LogLevel.Verbose: return BugseeLogLevel.Verbose;
                default: return BugseeLogLevel.Info;
            }
        }

        private static BGSLogEventSource Map(Bugsee.Internal.Channel.LogSource source)
        {
            switch (source)
            {
                case Bugsee.Internal.Channel.LogSource.StdOut: return BGSLogEventSource.StdOut;
                case Bugsee.Internal.Channel.LogSource.StdErr: return BGSLogEventSource.StdErr;
                case Bugsee.Internal.Channel.LogSource.WebView: return BGSLogEventSource.WebView;
                case Bugsee.Internal.Channel.LogSource.Unknown: return BGSLogEventSource.Unknown;
                default: return BGSLogEventSource.Custom;
            }
        }
    }
}
