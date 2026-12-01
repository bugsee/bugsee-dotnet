using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Channel;
using BugseePlugin.Internal.Identity;
using BugseePlugin.Internal.Lifecycle;
using BugseePlugin.Internal.Privacy;
using BugseePlugin.Internal.Reports;

namespace BugseePlugin.Internal.Adapters.Ios
{
    /// <summary>
    /// The platform-neutral heart of the iOS adapter: wires the glue (through <see cref="IIosBridgeNative"/>) to the managed
    /// cores. The thin classes in Platforms/iOS only construct it over the real binding (<c>IosPlatformHost.EnsureStarted</c>).
    ///
    /// <see cref="Start"/> (idempotent):
    /// 1. compares the glue's wrapper type with <see cref="WrapperIdentity.TypeString"/> (2.4.3), never throwing;
    /// 2. makes sure the glue registered the wrapper (it does so from <c>+load</c>; this is the safety net) inside a
    ///    registration scope, so nothing is sent from inside it (5.1.1), and stores the channel ADAPTER (which reads the
    ///    native channel afresh on every call) in the holder;
    /// 3. installs the callbacks BEFORE any launch, with lifecycle events feeding the <see cref="ChannelHolder"/> first;
    /// 4. seeds the status from an optional source (4.4), and primes the screen measurement.
    /// Identity refinement keeps the glue's registered object, so it never mints a second channel.
    /// </summary>
    internal sealed class IosAdapterCore
    {
        private readonly object _gate = new object();
        private readonly IIosBridgeNative _bridge;
        private readonly IIosStatusSource? _status;
        private readonly IosDisplayMetrics _metrics;
        private bool _started;

        public IosAdapterCore(
            IIosBridgeNative bridge,
            IIosMainThread main,
            IIosScreenProbe screen,
            IIosStatusSource? statusSource = null,
            IDeadlineScheduler? scheduler = null,
            IBacklogScheduler? backlogScheduler = null)
        {
            _bridge = bridge ?? throw new ArgumentNullException(nameof(bridge));
            if (main == null) throw new ArgumentNullException(nameof(main));
            if (screen == null) throw new ArgumentNullException(nameof(screen));
            _status = statusSource;

            Channel = new ChannelHolder(scheduler: backlogScheduler);
            Lifecycle = new LifecycleDispatcher { Observer = e => { TryAttachChannel(); Channel.OnLifecycle(e); } };
            Identity = new IdentityHolder(WrapperIdentity.Bootstrap(bridge.WrapperVersion));
            _metrics = new IosDisplayMetrics(screen, main);
            SecureRegions = new SecureRegionRegistry(NativeUnit.Points, _metrics);
            ReportHandlers = new IosReportHandlerRouter(main, scheduler);
            NativeChannel = new IosWrapperChannel(bridge);
            Launcher = new IosLaunchCoordinator(bridge, TryAttachChannel);
            Callbacks = new IosWrapperCallbacks(Lifecycle, new IosDataRequestRouter(), new IosSecureRectanglesBridge(SecureRegions), ReportHandlers);
        }

        public ChannelHolder Channel { get; }
        public LifecycleDispatcher Lifecycle { get; }
        public IdentityHolder Identity { get; }
        public SecureRegionRegistry SecureRegions { get; }
        public IosReportHandlerRouter ReportHandlers { get; }
        public IosWrapperChannel NativeChannel { get; }
        public IosLaunchCoordinator Launcher { get; }
        public IosWrapperCallbacks Callbacks { get; }

        /// <summary>True when the glue's compiled wrapper type is not the managed one (a build mix-up). The adapter still works; the facade decides.</summary>
        public bool WrapperTypeMismatch { get; private set; }

        public bool IsStarted
        {
            get { lock (_gate) { return _started; } }
        }

        /// <summary>Attaches the channel adapter when the glue has one and the holder has none yet. Cheap; safe to call often.</summary>
        public void TryAttachChannel()
        {
            if (Channel.Current == null && _bridge.GetChannel() != null)
            {
                Channel.OnChannelAvailable(NativeChannel);
            }
        }

        public void Start()
        {
            lock (_gate)
            {
                if (_started) return;

                WrapperTypeMismatch = !WrapperIdentity.IsSameTypeSpelling(_bridge.WrapperType);

                using (Channel.EnterRegistration())
                {
                    _bridge.EnsureRegistered();
                    TryAttachChannel();
                }

                _bridge.SetCallbacks(Callbacks);

                // Native registration and the callbacks are in place: only now is the adapter started. A throw above leaves
                // _started false, so a later Start retries (the steps are idempotent).
                _started = true;

                var seeded = _status?.Read();
                if (seeded.HasValue && seeded.Value != SdkStatus.NotLaunched)
                {
                    Channel.SetStatus(seeded.Value);
                }
                _metrics.Prime();
            }
        }

        /// <summary>
        /// Replaces the identity (workbook 2.4.2) and tells the glue. The version stays the glue's compiled one. The glue keeps
        /// its registered object, so the SDK sends no new channel. Non-string context values are dropped (3.2). Serialized.
        /// </summary>
        public WrapperIdentity RefineIdentity(string? build, IEnumerable<KeyValuePair<string, object?>>? context)
        {
            lock (_gate)
            {
                var next = Identity.Current.Refine(Identity.Current.Version, build, context);
                Identity.Replace(next);
                _bridge.RefineIdentity(next.Build, next.Context);
                return next;
            }
        }

        /// <summary>
        /// The glue's delete (it hops to main inside). The completion runs once at most and never throws into the SDK thread; a native
        /// throw is reported as <c>false</c> and nothing about it is kept.
        /// </summary>
        public void DeleteCollectedData(bool includingIntermediate, bool includingBundles, Action<bool>? completed)
        {
            var done = 0;
            void Complete(bool ok)
            {
                if (System.Threading.Interlocked.Exchange(ref done, 1) != 0) return;
                try { completed?.Invoke(ok); }
                catch (Exception) { }
            }

            try
            {
                _bridge.DeleteCollectedData(includingIntermediate, includingBundles, Complete);
            }
            catch (Exception)
            {
                Complete(false);
            }
        }

        /// <summary>Managed layer started after the SDK; no native status is bound yet (see the report), so the facade may seed it.</summary>
        public void SeedStatus(SdkStatus status) => Channel.SetStatus(status);
    }
}
