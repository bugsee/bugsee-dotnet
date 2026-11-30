using System;
using System.Collections.Generic;
using Bugsee.Internal.Channel;
using Bugsee.Internal.Lifecycle;
using Bugsee.Internal.Options;
using Bugsee.Internal.Safety;

namespace Bugsee.Internal.Adapters.Ios
{
    /// <summary>What the facade hands the iOS launch (options already in the shared key vocabulary).</summary>
    internal sealed class IosLaunchRequest
    {
        public IosLaunchRequest(string token, IReadOnlyDictionary<string, object?>? options, CrashSignals? crashSignals)
        {
            Token = token;
            Options = options;
            CrashSignals = crashSignals;
        }

        public string Token { get; }
        public IReadOnlyDictionary<string, object?>? Options { get; }

        /// <summary>
        /// Explicit crash signals, or null. This layer applies NO default: the facade passes
        /// <see cref="CrashSignalMask.DefaultForDotNet()"/> (a proposal pending the SDK team) when the embedder chose nothing.
        /// </summary>
        public CrashSignals? CrashSignals { get; }
    }

    /// <summary>Which keys the per-platform gate removed (names only, never values).</summary>
    internal sealed class IosLaunchReport
    {
        public IosLaunchReport(IReadOnlyList<string> droppedForPlatform, IReadOnlyList<string> unknown, bool submitted)
        {
            DroppedForPlatform = droppedForPlatform;
            Unknown = unknown;
            Submitted = submitted;
        }

        public IReadOnlyList<string> DroppedForPlatform { get; }
        public IReadOnlyList<string> Unknown { get; }

        /// <summary>False when the launch was refused here (empty token) and the SDK was not touched.</summary>
        public bool Submitted { get; }
    }

    /// <summary>
    /// The launch/stop input side of the glue helper. The glue adds <c>wrapper_info {type "DOTNET", version, build}</c> and
    /// the main-thread hop; this class: gates the options to the iOS key set (iOS drops unknown keys silently), validates an
    /// explicit crash mask, passes it only when supplied, and seeds the channel status from the launch and stop callbacks
    /// so network events (held until Launched) and everything else are not stuck if an event was missed.
    /// Seeding is monotonic: it never replaces a status a lifecycle event already set.
    /// </summary>
    internal sealed class IosLaunchCoordinator
    {
        private readonly IIosBridgeNative _bridge;
        private readonly ChannelHolder _holder;

        public IosLaunchCoordinator(IIosBridgeNative bridge, ChannelHolder holder)
        {
            _bridge = bridge ?? throw new ArgumentNullException(nameof(bridge));
            _holder = holder ?? throw new ArgumentNullException(nameof(holder));
        }

        public IosLaunchReport Launch(IosLaunchRequest request, Action<bool>? started)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));

            // Validated BEFORE anything native happens; the message names the rule, not the value.
            int? crash = request.CrashSignals.HasValue ? CrashSignalMask.ToOptionValue(request.CrashSignals.Value) : (int?)null;
            var gated = OptionKeyGate.Gate(NativePlatform.Ios, request.Options ?? new Dictionary<string, object?>());

            if (string.IsNullOrWhiteSpace(request.Token))
            {
                Invoke(started, false);
                return new IosLaunchReport(gated.DroppedForPlatform, gated.Unknown, false);
            }

            _bridge.Launch(request.Token, gated.Accepted, crash, accepted =>
            {
                if (accepted)
                {
                    var status = _holder.Status;
                    if (status == SdkStatus.NotLaunched || status == SdkStatus.Stopped)
                    {
                        _holder.SetStatus(SdkStatus.Launching);
                    }
                }
                Invoke(started, accepted);
            });
            return new IosLaunchReport(gated.DroppedForPlatform, gated.Unknown, true);
        }

        public void Stop(Action? completion)
        {
            _bridge.Stop(() =>
            {
                if (_holder.Status == SdkStatus.Stopping)
                {
                    _holder.SetStatus(SdkStatus.Stopped);
                }
                if (completion != null) Invoke(completion);
            });
        }

        private static void Invoke(Action<bool>? callback, bool value)
        {
            if (callback == null) return;
            try { callback(value); }
            catch (Exception) { /* a caller's callback never unwinds into the SDK thread */ }
        }

        private static void Invoke(Action callback)
        {
            try { callback(); }
            catch (Exception) { }
        }
    }
}
