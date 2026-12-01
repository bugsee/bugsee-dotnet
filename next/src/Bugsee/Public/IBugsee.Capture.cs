using System;
using System.Net.Http;

namespace BugseePlugin
{
    public partial interface IBugsee
    {
        /// <summary>See <see cref="Bugsee.SetLogFilter(Action{IBugseeLogEvent, Action{IBugseeLogEvent?}}?)"/>.</summary>
        void SetLogFilter(Action<IBugseeLogEvent, Action<IBugseeLogEvent?>>? handler);

        /// <summary>See <see cref="Bugsee.SetLogFilter(Func{BugseeLogEvent, BugseeLogEvent?}?)"/>.</summary>
        void SetLogFilter(Func<BugseeLogEvent, BugseeLogEvent?>? filter);

        /// <summary>See <see cref="Bugsee.ClearLogFilter"/>.</summary>
        void ClearLogFilter();

        /// <summary>See <see cref="Bugsee.SetNetworkEventFilter(Action{IBugseeNetworkEvent, Action{IBugseeNetworkEvent?}}?)"/>.</summary>
        void SetNetworkEventFilter(Action<IBugseeNetworkEvent, Action<IBugseeNetworkEvent?>>? handler);

        /// <summary>See <see cref="Bugsee.SetNetworkEventFilter(Func{BugseeNetworkEventInfo, BugseeNetworkEventInfo?}?)"/>.</summary>
        void SetNetworkEventFilter(Func<BugseeNetworkEventInfo, BugseeNetworkEventInfo?>? filter);

        /// <summary>See <see cref="Bugsee.ClearNetworkEventFilter"/>.</summary>
        void ClearNetworkEventFilter();

        /// <summary>See <see cref="Bugsee.AddLogEntry"/>.</summary>
        bool AddLogEntry(string? tag, string? message, BugseeLogLevel level = BugseeLogLevel.Debug);

        /// <summary>See <see cref="Bugsee.AddNetworkEvent"/>.</summary>
        bool AddNetworkEvent(BugseeNetworkEventInfo? networkEvent);

        /// <summary>See <see cref="Bugsee.GetHttpMessageHandler()"/>.</summary>
        HttpMessageHandler GetHttpMessageHandler();

        /// <summary>See <see cref="Bugsee.GetHttpMessageHandler(HttpMessageHandler?)"/>.</summary>
        HttpMessageHandler GetHttpMessageHandler(HttpMessageHandler? handlerToWrap);

        /// <summary>See <see cref="Bugsee.InstallTraceListener"/>.</summary>
        void InstallTraceListener();

        /// <summary>See <see cref="Bugsee.UninstallTraceListener"/>.</summary>
        void UninstallTraceListener();

        /// <summary>See <see cref="Bugsee.CaptureConsole"/>.</summary>
        void CaptureConsole(bool enabled);
    }
}

namespace BugseePlugin.Internal.Facade.Core
{
    internal sealed partial class BugseeInstance
    {
        public void SetLogFilter(Action<IBugseeLogEvent, Action<IBugseeLogEvent?>>? handler) => Bugsee.SetLogFilter(handler);

        public void SetLogFilter(Func<BugseeLogEvent, BugseeLogEvent?>? filter) => Bugsee.SetLogFilter(filter);

        public void ClearLogFilter() => Bugsee.ClearLogFilter();

        public void SetNetworkEventFilter(Action<IBugseeNetworkEvent, Action<IBugseeNetworkEvent?>>? handler) => Bugsee.SetNetworkEventFilter(handler);

        public void SetNetworkEventFilter(Func<BugseeNetworkEventInfo, BugseeNetworkEventInfo?>? filter) => Bugsee.SetNetworkEventFilter(filter);

        public void ClearNetworkEventFilter() => Bugsee.ClearNetworkEventFilter();

        public bool AddLogEntry(string? tag, string? message, BugseeLogLevel level = BugseeLogLevel.Debug) => Bugsee.AddLogEntry(tag, message, level);

        public bool AddNetworkEvent(BugseeNetworkEventInfo? networkEvent) => Bugsee.AddNetworkEvent(networkEvent);

        public HttpMessageHandler GetHttpMessageHandler() => Bugsee.GetHttpMessageHandler();

        public HttpMessageHandler GetHttpMessageHandler(HttpMessageHandler? handlerToWrap) => Bugsee.GetHttpMessageHandler(handlerToWrap);

        public void InstallTraceListener() => Bugsee.InstallTraceListener();

        public void UninstallTraceListener() => Bugsee.UninstallTraceListener();

        public void CaptureConsole(bool enabled) => Bugsee.CaptureConsole(enabled);
    }
}
