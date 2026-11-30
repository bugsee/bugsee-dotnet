using System;
using BugseePlugin.Internal.Channel;
using BugseePlugin.Internal.Identity;
using BugseePlugin.Internal.Lifecycle;
using BugseePlugin.Internal.Privacy;
using BugseePlugin.Internal.Reports;

namespace BugseePlugin.Internal.Adapters.Droid;

/// <summary>
/// Everything of the Android adapter that does not need an Android type. The platform host builds one over the real
/// binding; the tests build one over fakes. The native side registered the wrapper before the managed runtime existed
/// (provider, workbook 2.1/2.2); this class ATTACHES to it, in this order (see <see cref="EnsureStarted"/>):
/// 1. attach the delegate (events start flowing),
/// 2. take the CURRENT native channel, probe it, and hand it to <see cref="ChannelHolder"/>,
/// 3. seed the status from the SDK (events dropped before step 1 are gone, 4.4).
/// It never calls <c>notifyWrapperReady</c> by itself: <see cref="ReleaseStartupHold"/> is the contract, the facade phase
/// calls it once launch is done. The hold is decided ON by default but is currently OFF in the bindings manifest because no production
/// Android lifecycle seam calls this yet (phase b); the meta-data must be added together with that seam.
/// </summary>
internal sealed class AndroidAdapterCore : IAndroidWrapperEvents
{
    private readonly IAndroidWrapperNative _native;
    private readonly ChannelHolder _holder;
    private readonly LifecycleDispatcher _lifecycle;
    private readonly AndroidStatusSeeder _seeder;
    private readonly AndroidSecureRectanglePublisher _publisher;
    private readonly AndroidDataRequestRouter _router;
    private readonly AndroidReportHandlerGlue _reports;
    private readonly object _startGate = new object();
    private bool _started;
    private AndroidChannelAdapter? _adapter;

    public AndroidAdapterCore(
        IAndroidWrapperNative native,
        IAndroidDisplayMetrics displays,
        ChannelHolder holder,
        LifecycleDispatcher lifecycle,
        IdentityHolder identity,
        SecureRegionRegistry registry,
        AndroidDataRequestRouter router,
        AndroidReportHandlerGlue reports)
    {
        _native = native ?? throw new ArgumentNullException(nameof(native));
        _holder = holder ?? throw new ArgumentNullException(nameof(holder));
        _lifecycle = lifecycle ?? throw new ArgumentNullException(nameof(lifecycle));
        _router = router ?? throw new ArgumentNullException(nameof(router));
        _reports = reports ?? throw new ArgumentNullException(nameof(reports));
        if (displays == null) throw new ArgumentNullException(nameof(displays));
        if (identity == null) throw new ArgumentNullException(nameof(identity));
        if (registry == null) throw new ArgumentNullException(nameof(registry));

        _seeder = new AndroidStatusSeeder(holder);
        _publisher = new AndroidSecureRectanglePublisher(registry, native, displays);
        Identity = new AndroidIdentityRefiner(identity, native);
        _lifecycle.Observer = OnObservedEvent;
    }

    public AndroidIdentityRefiner Identity { get; }

    public AndroidSecureRectanglePublisher SecureRectangles => _publisher;

    public bool IsStarted
    {
        get { lock (_startGate) { return _started; } }
    }

    /// <summary>True once a channel was handed to the holder.</summary>
    public bool HasChannel => _holder.Current != null;

    /// <summary>The capabilities probed from the runtime SDK; None before a channel was attached.</summary>
    public ChannelCapabilities Capabilities => _adapter?.Capabilities ?? ChannelCapabilities.None;

    /// <summary>Idempotent. Safe to call again to retry a channel that was not there yet.</summary>
    public void EnsureStarted()
    {
        lock (_startGate)
        {
            if (!_started)
            {
                _native.SetDelegate(this);
                _started = true;
            }
        }
        TryAttachChannel();
        _seeder.Seed(_native);
    }

    /// <summary>
    /// Takes the native channel if the holder has none yet. The native side stores the channel when the SDK delivers it and
    /// the managed side cannot be told, so this is also tried on every lifecycle event until it succeeds. Capabilities are
    /// probed once: a re-registration at runtime is the same SDK, so the answer does not change.
    /// </summary>
    public bool TryAttachChannel()
    {
        if (_holder.Current != null) return true;
        lock (_startGate)
        {
            if (_holder.Current != null) return true;
            var native = _native.GetChannel();
            if (native == null) return false;
            var capabilities = AndroidChannelCapabilityProbe.Probe(native.DeclaredMethods);
            // Resolve on every call: the native static always holds the latest channel (5.1).
            var adapter = new AndroidChannelAdapter(_native.GetChannel, capabilities);
            _adapter = adapter;
            _holder.OnChannelAvailable(adapter);
        }
        _holder.Flush();
        return true;
    }

    /// <summary>
    /// Publishes every display's secure rectangles, THEN tells the SDK the managed side is ready (workbook 6.6.4: the hold
    /// exists so nothing is recorded before the first publication). Never called automatically. Returns false when the
    /// call could not be made; the hold then stays (recording stays blacked out, the SDK warns after 15 s) and the call may be retried.
    /// </summary>
    public bool ReleaseStartupHold()
    {
        try
        {
            _publisher.PublishAll();
            _native.NotifyWrapperReady();
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    // ---------------------------------------------------------------- IAndroidWrapperEvents

    public void OnLifecycleEvent(string? name, object? data) => _lifecycle.OnLifecycleEvent(name, data);

    public void RequestData(string? dataType, Action<string?> reply) => _router.Route(dataType, reply);

    public void OnReport(ReportHook hook, object? report, string? reportId, string? threadName, Action completion)
        => _reports.OnHook(hook, report, reportId, threadName, isTerminating: false, completion);

    // ----------------------------------------------------------------

    private void OnObservedEvent(LifecycleEvent lifecycleEvent)
    {
        // The channel first, so a Launching event that makes buffered items eligible finds somewhere to send them.
        // The status is tracked even when the attach fails: the dispatcher swallows an exception, which would skip the
        // seeder and leave the status stale. A failed attach is retried on the next event.
        try { TryAttachChannel(); }
        catch (Exception) { /* nothing from the native side is kept */ }
        _seeder.OnEvent(lifecycleEvent);
    }
}
