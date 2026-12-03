using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using BugseePlugin.Internal.Channel;
using BugseePlugin.Internal.Crash;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Identity;
using BugseePlugin.Internal.Lifecycle;
using BugseePlugin.Internal.Options;
using BugseePlugin.Internal.Safety;

namespace BugseePlugin.Internal.Facade.Lifecycle
{
    /// <summary>
    /// The managed lifecycle logic of the facade (rows A1 to A14 and E1) over the <see cref="INativeLifecycle"/> seam.
    ///
    /// Rules it keeps: no lock is held across a native call or a callback; the native launch, stop and delete are called
    /// inline on the caller's thread (nothing is posted); every completion is used exactly once and loses to its deadline
    /// (a late native answer changes nothing); the status comes from native lifecycle events (and the seed), and the one
    /// managed correction is "stopped" once the native stop completed; user handlers that throw never stop the others and
    /// never put an exception message anywhere; the Android startup hold is released on every launch path, failures included.
    /// </summary>
    internal sealed class LifecycleController
    {
        private static readonly EventHandler<BugseeStatusChangedEventArgs>[] NoStatusHandlers = new EventHandler<BugseeStatusChangedEventArgs>[0];
        private static readonly EventHandler<BugseeLifecycleEventArgs>[] NoEventHandlers = new EventHandler<BugseeLifecycleEventArgs>[0];

        private readonly object _gate = new object();
        private readonly INativeLifecycle _native;
        private readonly NativePlatform? _platform;
        private readonly IScheduler _scheduler;
        private readonly IRuntimeProbe _probe;
        private readonly string _wrapperVersion;
        private readonly Architecture _architecture;

        private readonly ProductionGate _recording;
        private SdkStatus _status;
        private bool _started;
        private bool _ignoreStopping;
        private bool _launchInFlight;
        private Task? _stopTask;
        private int _recordedByDeadline;
        private string? _lastToken;
        private BugseeLaunchOptions? _lastOptions;
        private bool _holdReleased;
        private bool _holdReleasing;
        private EventHandler<BugseeStatusChangedEventArgs>[] _statusHandlers = NoStatusHandlers;
        private EventHandler<BugseeLifecycleEventArgs>[] _eventHandlers = NoEventHandlers;
        private Action<BugseeLifecycleEventType>? _oldHandler;
        private readonly List<Waiter> _waiters = new List<Waiter>();

        public LifecycleController(
            INativeLifecycle native,
            NativePlatform? platform,
            IScheduler scheduler,
            IRuntimeProbe probe,
            string wrapperVersion,
            Architecture architecture,
            ProductionGate? recording = null)
        {
            _recording = recording ?? new ProductionGate();
            _native = native;
            _platform = platform;
            _scheduler = scheduler;
            _probe = probe;
            _wrapperVersion = wrapperVersion;
            _architecture = architecture;
        }

        /// <summary>Test seam: replaces the production crash gate resolver.</summary>
        internal CrashGateResolver? CrashGateResolver { get; set; }

        private bool Supported => _platform != null && _native.IsAvailable;

        // ------------------------------------------------------------------ status and events (A6, E1)

        public BugseeStatus Status
        {
            get
            {
                EnsureStarted();
                lock (_gate)
                {
                    return ToPublic(_status);
                }
            }
        }

        public bool IsLaunched => Status == BugseeStatus.Launched;

        public void AddStatusChanged(EventHandler<BugseeStatusChangedEventArgs> handler)
        {
            if (handler == null) return;
            lock (_gate)
            {
                _statusHandlers = Append(_statusHandlers, handler);
            }
            EnsureStarted();
        }

        public void RemoveStatusChanged(EventHandler<BugseeStatusChangedEventArgs> handler)
        {
            if (handler == null) return;
            lock (_gate)
            {
                _statusHandlers = Remove(_statusHandlers, handler);
            }
        }

        public void AddLifecycleEvent(EventHandler<BugseeLifecycleEventArgs> handler)
        {
            if (handler == null) return;
            lock (_gate)
            {
                _eventHandlers = Append(_eventHandlers, handler);
            }
            EnsureStarted();
        }

        public void RemoveLifecycleEvent(EventHandler<BugseeLifecycleEventArgs> handler)
        {
            if (handler == null) return;
            lock (_gate)
            {
                _eventHandlers = Remove(_eventHandlers, handler);
            }
        }

        public void SetLifecycleHandler(Action<BugseeLifecycleEventType>? handler)
        {
            lock (_gate)
            {
                _oldHandler = handler;
            }
            if (handler != null)
            {
                EnsureStarted();
            }
        }

        /// <summary>Starts the seam once (callbacks, channel, status seed, identity refinement). Retried when it failed.</summary>
        private bool EnsureStarted()
        {
            if (!Supported)
            {
                return false;
            }
            lock (_gate)
            {
                if (_started)
                {
                    return true;
                }
            }

            try
            {
                _native.Start(OnNativeEvent);
            }
            catch (Exception ex)
            {
                FacadeDiagnostics.Warn(SafeError.Describe("Starting the native Bugsee adapter", ex));
                return false;
            }

            SdkStatus? seed = null;
            try
            {
                seed = _native.ReadStatus();
            }
            catch (Exception ex)
            {
                FacadeDiagnostics.Warn(SafeError.Describe("Reading the native Bugsee status", ex));
            }

            bool first;
            lock (_gate)
            {
                first = !_started;
                _started = true;
                if (first && seed.HasValue && seed.Value != SdkStatus.NotLaunched && _status == SdkStatus.NotLaunched)
                {
                    _status = seed.Value;
                }
            }
            if (first)
            {
                RefineIdentity();
            }
            return true;
        }

        private void RefineIdentity()
        {
            try
            {
                _native.RefineIdentity(_wrapperVersion, WrapperVersion.CurrentBuild, RuntimeFacts.Collect(_probe));
            }
            catch (Exception ex)
            {
                FacadeDiagnostics.Warn(SafeError.Describe("Refining the wrapper identity", ex));
            }
        }

        private void OnNativeEvent(LifecycleEvent native)
        {
            (SdkStatus Before, SdkStatus After)? change = null;
            EventHandler<BugseeStatusChangedEventArgs>[] statusHandlers;
            EventHandler<BugseeLifecycleEventArgs>[] eventHandlers;
            Action<BugseeLifecycleEventType>? oldHandler;

            lock (_gate)
            {
                if (native.StatusChange is SdkStatus next)
                {
                    if (next == SdkStatus.Stopping && _ignoreStopping)
                    {
                        // The native stop already completed and the status was settled; this event is late.
                    }
                    else
                    {
                        if (next == SdkStatus.Launching || next == SdkStatus.Launched)
                        {
                            _ignoreStopping = false;
                        }
                        if (next != _status)
                        {
                            change = (_status, next);
                            _status = next;
                        }
                    }
                }
                statusHandlers = _statusHandlers;
                eventHandlers = _eventHandlers;
                oldHandler = _oldHandler;
            }

            if (change.HasValue)
            {
                RaiseStatusChanged(statusHandlers, change.Value.Before, change.Value.After);
            }
            if (native.StatusChange == SdkStatus.Launched)
            {
                ResolveWaiters();
                ReleaseHold();
            }

            var args = LifecycleEventMapper.ToArgs(native);
            foreach (var handler in eventHandlers)
            {
                try
                {
                    handler(null, args);
                }
                catch (Exception ex)
                {
                    FacadeDiagnostics.Warn(SafeError.Describe("A lifecycle event handler you supplied", ex));
                }
            }
            if (oldHandler != null && args.Type != BugseeLifecycleEventType.Unknown)
            {
                try
                {
                    oldHandler(args.Type);
                }
                catch (Exception ex)
                {
                    FacadeDiagnostics.Warn(SafeError.Describe("The lifecycle event handler you supplied", ex));
                }
            }
        }

        private void RaiseStatusChanged(EventHandler<BugseeStatusChangedEventArgs>[] handlers, SdkStatus before, SdkStatus after)
        {
            var args = new BugseeStatusChangedEventArgs(ToPublic(after), ToPublic(before));
            foreach (var handler in handlers)
            {
                try
                {
                    handler(null, args);
                }
                catch (Exception ex)
                {
                    FacadeDiagnostics.Warn(SafeError.Describe("A status handler you supplied", ex));
                }
            }
        }

        // ------------------------------------------------------------------ launch (A1, A2, A14)

        public Task<LaunchResult> LaunchAsync(string? token, BugseeLaunchOptions? options)
        {
            if (!Supported)
            {
                return Task.FromResult(LaunchResult.Unsupported);
            }
            if (!EnsureStarted())
            {
                ReleaseHold();
                return Task.FromResult(LaunchResult.Refused);
            }
            if (string.IsNullOrWhiteSpace(token))
            {
                ReleaseHold();
                return Task.FromResult(LaunchResult.InvalidToken);
            }

            LaunchPlan plan;
            try
            {
                plan = LaunchOptionsTranslator.Translate(_platform!.Value, options, _native.AndroidNdkPresent, _architecture, CrashGateResolver);
            }
            catch (Exception ex)
            {
                FacadeDiagnostics.Warn(SafeError.Describe("Reading the launch options", ex));
                ReleaseHold();
                return Task.FromResult(LaunchResult.Refused);
            }
            if (!plan.Ok)
            {
                FacadeDiagnostics.Warn("LaunchAsync: the option '"
                    + (plan.Failure == LaunchPlanFailure.InvalidEndpoint ? "Endpoint" : "CrashSignals")
                    + "' is invalid; the launch was refused.");
                ReleaseHold();
                return Task.FromResult(LaunchResult.Refused);
            }
            WarnAboutSkippedOptions(plan);

            if (plan.HoldRelease == BugseeStartupHoldRelease.Early)
            {
                ReleaseHold();
            }

            LaunchResult? refused = null;
            lock (_gate)
            {
                if (_launchInFlight)
                {
                    refused = LaunchResult.AlreadyRunning;
                }
                else if (_stopTask != null || _status == SdkStatus.Stopping)
                {
                    refused = LaunchResult.StopInProgress;
                }
                else if (_status == SdkStatus.Launching || _status == SdkStatus.Launched)
                {
                    refused = LaunchResult.AlreadyRunning;
                }
                else
                {
                    _launchInFlight = true;
                }
            }
            if (refused.HasValue)
            {
                ReleaseHold();
                return Task.FromResult(refused.Value);
            }

            // The launch is accepted: a later launch starts clean. If the native SDK definitively refuses it, a stopped SDK goes back to discarding.
            var reopenOnRefusal = _recording.IsDiscarding;
            _recording.End();
            void ReopenIfStopped()
            {
                if (!reopenOnRefusal) return;
                bool stopped;
                lock (_gate) { stopped = _status == SdkStatus.Stopped || _status == SdkStatus.NotLaunched; }
                if (stopped) _recording.Begin();
            }

            var completion = new TaskCompletionSource<LaunchResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            var gate = new DeadlineGate();
            void Finish(LaunchResult result)
            {
                lock (_gate)
                {
                    _launchInFlight = false;
                    if (result == LaunchResult.Launched || result == LaunchResult.Deferred)
                    {
                        _lastToken = token;
                        _lastOptions = options;
                        _recordedByDeadline++; // a newer record: an older launch's late refusal must not erase it
                    }
                }
                ReleaseHold();
                completion.TrySetResult(result);
            }

            // The deadline answers Refused ("no answer in time") but cannot cancel the native launch, which may still reach Launched. So the
            // token and options are remembered from that moment (RelaunchAsync keeps working) and forgotten only if the native SDK later
            // refuses. A retry LaunchAsync before any native event can still start a second native launch; the SDK arbitrates those.
            var deadlineSeq = 0;
            gate.Arm(_scheduler, LifecycleTimings.Launch, () =>
            {
                lock (_gate)
                {
                    _lastToken = token;
                    _lastOptions = options;
                    deadlineSeq = ++_recordedByDeadline;
                }
                Finish(LaunchResult.Refused);
            });
            try
            {
                _native.Launch(new NativeLaunchRequest(token!, plan), accepted =>
                {
                    if (!accepted) ReopenIfStopped();
                    if (gate.TryFinish())
                    {
                        Finish(accepted ? ClassifyAccepted() : LaunchResult.Refused);
                        return;
                    }
                    if (!accepted)
                    {
                        lock (_gate)
                        {
                            // A late definitive refusal: forget what the deadline recorded, unless a newer launch recorded its own.
                            if (deadlineSeq != 0 && deadlineSeq == _recordedByDeadline)
                            {
                                _lastToken = null;
                                _lastOptions = null;
                            }
                        }
                    }
                });
                InstallCrashGate(plan);
            }
            catch (Exception ex)
            {
                FacadeDiagnostics.Warn(SafeError.Describe("The native launch", ex));
                ReopenIfStopped();
                if (gate.TryFinish())
                {
                    Finish(LaunchResult.Refused);
                }
            }
            return completion.Task;
        }

        /// <summary>Inline, right after the native launch call returned (docs/facade/p7-crashgate.md section 6); never throws.</summary>
        private static void InstallCrashGate(LaunchPlan plan)
        {
            try
            {
                plan.CrashGate?.AfterLaunch();
            }
            catch (Exception)
            {
                // The gate never breaks a launch.
            }
        }

        /// <summary>The native SDK said "accepted" (not "capturing"): running or starting is Launched, anything else Deferred.</summary>
        private LaunchResult ClassifyAccepted()
        {
            lock (_gate)
            {
                return _status == SdkStatus.Launched || _status == SdkStatus.Launching ? LaunchResult.Launched : LaunchResult.Deferred;
            }
        }

        private static void WarnAboutSkippedOptions(LaunchPlan plan)
        {
            if (plan.DroppedForPlatform.Count == 0 && plan.Unknown.Count == 0 && plan.StoredOnly.Count == 0)
            {
                return;
            }
            // Names only (SDK option keys, property names); never a value.
            FacadeDiagnostics.Warn("LaunchAsync: options not sent to this platform's SDK: "
                + string.Join(", ", Concat(plan.DroppedForPlatform, plan.Unknown, plan.StoredOnly)) + ".");
        }

        private static IEnumerable<string> Concat(params IReadOnlyList<string>[] lists)
        {
            foreach (var list in lists)
            {
                foreach (var item in list)
                {
                    yield return item;
                }
            }
        }

        /// <summary>
        /// Releases the Android startup hold: published rectangles, then <c>notifyWrapperReady</c> (facade plan A14). Called on
        /// every launch path and on the Launched event; a successful release is never repeated, a failed one is retried by the
        /// next call. Never throws. iOS has no hold.
        /// </summary>
        private void ReleaseHold()
        {
            if (_platform != NativePlatform.Android || !_native.IsAvailable)
            {
                return;
            }
            lock (_gate)
            {
                if (_holdReleased || _holdReleasing)
                {
                    return;
                }
                _holdReleasing = true;
            }
            var released = false;
            try
            {
                released = _native.ReleaseStartupHold();
            }
            catch (Exception ex)
            {
                FacadeDiagnostics.Warn(SafeError.Describe("Releasing the Android startup hold", ex));
            }
            lock (_gate)
            {
                _holdReleasing = false;
                if (released)
                {
                    _holdReleased = true;
                }
            }
        }

        // ------------------------------------------------------------------ stop and relaunch (A4, A5)

        public Task StopAsync()
        {
            if (!Supported || !EnsureStarted())
            {
                return Task.CompletedTask;
            }

            var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            lock (_gate)
            {
                if (_stopTask != null)
                {
                    return _stopTask;
                }
                if (!_launchInFlight && (_status == SdkStatus.NotLaunched || _status == SdkStatus.Stopped))
                {
                    return Task.CompletedTask;
                }
                _stopTask = completion.Task;
            }
            // A user stop of a running or starting SDK: from here nothing the app records is kept (ProductionGate).
            _recording.Begin();

            var gate = new DeadlineGate();
            void Finish(bool settled)
            {
                (SdkStatus Before, SdkStatus After)? change = null;
                EventHandler<BugseeStatusChangedEventArgs>[] handlers;
                lock (_gate)
                {
                    _stopTask = null;
                    handlers = _statusHandlers;
                    if (settled && (_status == SdkStatus.Launched || _status == SdkStatus.Launching || _status == SdkStatus.Stopping))
                    {
                        change = (_status, SdkStatus.Stopped);
                        _status = SdkStatus.Stopped;
                        _ignoreStopping = true;
                    }
                }
                if (change.HasValue)
                {
                    RaiseStatusChanged(handlers, change.Value.Before, change.Value.After);
                }
                completion.TrySetResult(true);
            }

            gate.Arm(_scheduler, LifecycleTimings.Stop, () => Finish(false));
            try
            {
                _native.Stop(() =>
                {
                    if (gate.TryFinish())
                    {
                        Finish(true);
                    }
                });
            }
            catch (Exception ex)
            {
                FacadeDiagnostics.Warn(SafeError.Describe("The native stop", ex));
                if (gate.TryFinish())
                {
                    Finish(false);
                }
            }
            return completion.Task;
        }

        public Task<LaunchResult> RelaunchAsync(BugseeLaunchOptions? options)
        {
            if (!Supported)
            {
                return Task.FromResult(LaunchResult.Unsupported);
            }
            string? token;
            BugseeLaunchOptions? previous;
            lock (_gate)
            {
                token = _lastToken;
                previous = _lastOptions;
            }
            if (token == null)
            {
                return Task.FromResult(LaunchResult.InvalidToken);
            }
            return StopThenLaunchAsync(token, options ?? previous);
        }

        private async Task<LaunchResult> StopThenLaunchAsync(string token, BugseeLaunchOptions? options)
        {
            await StopAsync().ConfigureAwait(false);
            return await LaunchAsync(token, options).ConfigureAwait(false);
        }

        // ------------------------------------------------------------------ wait (A3)

        public Task<bool> WaitUntilLaunchedAsync(TimeSpan? timeout, CancellationToken cancellationToken)
        {
            if (!Supported || !EnsureStarted() || cancellationToken.IsCancellationRequested)
            {
                return Task.FromResult(false);
            }

            var waiter = new Waiter();
            lock (_gate)
            {
                if (_status == SdkStatus.Launched)
                {
                    return Task.FromResult(true);
                }
                if (timeout.HasValue && timeout.Value <= TimeSpan.Zero)
                {
                    return Task.FromResult(false);
                }
                _waiters.Add(waiter);
            }

            if (timeout.HasValue)
            {
                waiter.Attach(_scheduler.Schedule(timeout.Value, () => CompleteWaiter(waiter, false)));
            }
            if (cancellationToken.CanBeCanceled)
            {
                waiter.Attach(cancellationToken.Register(() => CompleteWaiter(waiter, false)));
            }
            return waiter.Task;
        }

        private void CompleteWaiter(Waiter waiter, bool launched)
        {
            bool owned;
            lock (_gate)
            {
                owned = _waiters.Remove(waiter);
            }
            if (owned)
            {
                waiter.Complete(launched);
            }
        }

        private void ResolveWaiters()
        {
            Waiter[] all;
            lock (_gate)
            {
                all = _waiters.ToArray();
                _waiters.Clear();
            }
            foreach (var waiter in all)
            {
                waiter.Complete(true);
            }
        }

        private sealed class Waiter
        {
            private readonly object _lock = new object();
            private readonly TaskCompletionSource<bool> _tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            private readonly List<IDisposable> _resources = new List<IDisposable>();
            private bool _done;

            public Task<bool> Task => _tcs.Task;

            public void Attach(IDisposable resource)
            {
                lock (_lock)
                {
                    if (!_done)
                    {
                        _resources.Add(resource);
                        return;
                    }
                }
                resource.Dispose();
            }

            public void Attach(CancellationTokenRegistration registration) => Attach(new RegistrationDisposable(registration));

            public void Complete(bool result)
            {
                IDisposable[] toDispose;
                lock (_lock)
                {
                    if (_done)
                    {
                        return;
                    }
                    _done = true;
                    toDispose = _resources.ToArray();
                    _resources.Clear();
                }
                foreach (var resource in toDispose)
                {
                    resource.Dispose();
                }
                _tcs.TrySetResult(result);
            }

            private sealed class RegistrationDisposable : IDisposable
            {
                private readonly CancellationTokenRegistration _registration;

                public RegistrationDisposable(CancellationTokenRegistration registration) => _registration = registration;

                public void Dispose() => _registration.Dispose();
            }
        }

        // ------------------------------------------------------------------ data deletion (A9)

        public Task<bool> DeleteCollectedDataAsync(bool includingIntermediate, bool includingBundles)
        {
            if (!Supported || !EnsureStarted())
            {
                return Task.FromResult(false);
            }
            lock (_gate)
            {
                if (_launchInFlight || _stopTask != null
                    || _status == SdkStatus.Launched || _status == SdkStatus.Launching || _status == SdkStatus.Stopping)
                {
                    // Deleting under a running SDK is refused at once, with no native call.
                    return Task.FromResult(false);
                }
            }

            var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var gate = new DeadlineGate();
            gate.Arm(_scheduler, LifecycleTimings.Delete, () => completion.TrySetResult(false));
            try
            {
                _native.DeleteCollectedData(includingIntermediate, includingBundles, success =>
                {
                    if (gate.TryFinish())
                    {
                        completion.TrySetResult(success);
                    }
                });
            }
            catch (Exception ex)
            {
                FacadeDiagnostics.Warn(SafeError.Describe("Deleting the collected data", ex));
                if (gate.TryFinish())
                {
                    completion.TrySetResult(false);
                }
            }
            return completion.Task;
        }

        // ------------------------------------------------------------------ reads (A8, A10)

        public IReadOnlyDictionary<string, object> GetLaunchOptions(bool host)
        {
            var result = new Dictionary<string, object>(StringComparer.Ordinal);
            if (!Supported)
            {
                return new ReadOnlyDictionary<string, object>(result);
            }
            IReadOnlyDictionary<string, object?>? raw;
            try
            {
                raw = _native.ReadLaunchOptions(host);
            }
            catch (Exception ex)
            {
                FacadeDiagnostics.Warn(SafeError.Describe("Reading the launch options", ex));
                return new ReadOnlyDictionary<string, object>(result);
            }
            if (raw != null)
            {
                foreach (var pair in OptionKeyGate.WithoutHidden(raw))
                {
                    if (pair.Value != null)
                    {
                        result[pair.Key] = pair.Value;
                    }
                }
            }
            return new ReadOnlyDictionary<string, object>(result);
        }

        public BugseeVersionInfo Version
        {
            get
            {
                string? nativeVersion = null;
                string? nativeBuild = null;
                if (Supported)
                {
                    try
                    {
                        nativeVersion = _native.NativeSdkVersion;
                        nativeBuild = _native.NativeSdkBuild;
                    }
                    catch (Exception ex)
                    {
                        FacadeDiagnostics.Warn(SafeError.Describe("Reading the native SDK version", ex));
                    }
                }
                return new BugseeVersionInfo(
                    _wrapperVersion,
                    string.IsNullOrWhiteSpace(nativeVersion) ? WrapperIdentity.Unknown : nativeVersion!.Trim(),
                    string.IsNullOrWhiteSpace(nativeBuild) ? null : nativeBuild!.Trim());
            }
        }

        // ------------------------------------------------------------------ helpers

        private static BugseeStatus ToPublic(SdkStatus status) => status switch
        {
            SdkStatus.Launching => BugseeStatus.Launching,
            SdkStatus.Launched => BugseeStatus.Launched,
            SdkStatus.Stopping => BugseeStatus.Stopping,
            SdkStatus.Stopped => BugseeStatus.Stopped,
            _ => BugseeStatus.NotLaunched,
        };

        private static T[] Append<T>(T[] source, T item)
        {
            var next = new T[source.Length + 1];
            Array.Copy(source, next, source.Length);
            next[source.Length] = item;
            return next;
        }

        private static T[] Remove<T>(T[] source, T item) where T : class
        {
            var index = Array.LastIndexOf(source, item);
            if (index < 0)
            {
                return source;
            }
            var next = new T[source.Length - 1];
            Array.Copy(source, 0, next, 0, index);
            Array.Copy(source, index + 1, next, index, source.Length - index - 1);
            return next;
        }
    }
}
