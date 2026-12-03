using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Channel;
using BugseePlugin.Internal.Lifecycle;
using BugseePlugin.Internal.Options;
using BugseePlugin.Internal.Safety;

namespace BugseePlugin.Internal.Adapters.Ios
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
        /// <see cref="CrashSignalMask.DefaultForDotNet()"/> (decided from the SDK sources, docs/facade/crash-mask-decision.md; not device verified) when the embedder chose nothing.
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

        /// <summary>False when the launch was refused here (empty token) or the native hand-over threw, so the SDK did not start it.</summary>
        public bool Submitted { get; }
    }

    /// <summary>
    /// The launch/stop input side of the glue helper. The glue adds <c>wrapper_info {type "DOTNET", version, build}</c> and
    /// the main-thread hop; this class: gates the options to the iOS key set (iOS drops unknown keys silently), validates an
    /// explicit crash mask and passes it only when supplied. It does NOT write the channel status: the lifecycle events
    /// are the only status authority (workbook 4.6), because a seed from the launch callback races the lifecycle queue.
    /// </summary>
    internal sealed class IosLaunchCoordinator
    {
        private readonly IIosBridgeNative _bridge;
        private readonly Action? _beforeLaunch;

        public IosLaunchCoordinator(IIosBridgeNative bridge, Action? beforeLaunch = null)
        {
            _bridge = bridge ?? throw new ArgumentNullException(nameof(bridge));
            _beforeLaunch = beforeLaunch;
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

            try { _beforeLaunch?.Invoke(); } catch (Exception) { }
            try
            {
                _bridge.Launch(request.Token, gated.Accepted, crash, accepted => Invoke(started, accepted));
            }
            catch (Exception)
            {
                // The native conversion (an unsupported option value type) or the call itself threw before the SDK saw the
                // launch. Reported as "did not start"; nothing about the exception or the values is kept (privacy rule).
                Invoke(started, false);
                return new IosLaunchReport(gated.DroppedForPlatform, gated.Unknown, false);
            }
            return new IosLaunchReport(gated.DroppedForPlatform, gated.Unknown, true);
        }

        public void Stop(Action? completion)
        {
            _bridge.Stop(() =>
            {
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
