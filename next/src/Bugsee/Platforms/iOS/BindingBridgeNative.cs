using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Adapters.Ios;
using BugseePlugin.Bindings.iOS;
using Foundation;

namespace BugseePlugin.Platforms.Ios
{
    /// <summary><see cref="IIosBridgeNative"/> over the glue's <c>BGSNetBridge</c> statics. Conversions only; the main-thread hops are inside the glue.</summary>
    internal sealed class BindingBridgeNative : IIosBridgeNative
    {
        private IosWrapperDelegate? _delegate; // the glue holds the delegate strongly; this keeps it reachable from managed code as well

        public string WrapperType => BGSNetBridge.WrapperType;
        public string WrapperVersion => BGSNetBridge.WrapperVersion;

        public void EnsureRegistered() => BGSNetBridge.EnsureRegistered();

        public void SetCallbacks(IIosWrapperCallbacks? callbacks)
        {
            _delegate = callbacks == null ? null : new IosWrapperDelegate(callbacks);
            BGSNetBridge.SetDelegate(_delegate);
        }

        public IIosChannelNative? GetChannel()
        {
            var channel = BGSNetBridge.GetChannel();
            return channel == null ? null : new BindingChannelNative(channel);
        }

        public void RefineIdentity(string? build, IReadOnlyDictionary<string, string>? context)
        {
            NSDictionary<NSString, NSObject>? native = null;
            if (context != null && context.Count > 0)
            {
                var map = new Dictionary<string, object?>(context.Count, StringComparer.Ordinal);
                foreach (var pair in context) map[pair.Key] = pair.Value;
                native = NativeConversions.ToDictionary(map);
            }
            BGSNetBridge.RefineIdentity(build, native);
        }

        public void Launch(string token, IReadOnlyDictionary<string, object?>? options, int? crashSignals, Action<bool>? started)
        {
            var nativeOptions = options == null ? null : NativeConversions.ToDictionary(options);
            var nativeCrash = crashSignals.HasValue ? NSNumber.FromInt32(crashSignals.Value) : null;
            BGSNetBridge.Launch(token, nativeOptions, nativeCrash, started == null ? null : new BGSNetStartedHandler(ok => started(ok)));
        }

        public void Stop(Action? completion)
            => BGSNetBridge.Stop(completion == null ? null : new BGSNetCompletionHandler(() => completion()));

        public void ShowReportDialog(string? summary, string? description, int severity, IReadOnlyList<string>? labels)
        {
            string[]? array = null;
            if (labels != null)
            {
                array = new string[labels.Count];
                for (var i = 0; i < array.Length; i++) array[i] = labels[i];
            }
            BGSNetBridge.ShowReportDialog(summary, description, (Bindings.iOS.BugseeSeverityLevel)(ulong)severity, array);
        }

        public void DeleteCollectedData(bool includingIntermediate, bool includingBundles, Action<bool>? completion)
            => BGSNetBridge.DeleteCollectedData(includingIntermediate, includingBundles, completion == null ? null : new BGSNetDeleteHandler(ok => completion(ok)));
    }
}
