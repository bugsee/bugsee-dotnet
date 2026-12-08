using System;
using BugseePlugin.Internal.Channel;
using BugseePlugin.Internal.Lifecycle;

namespace BugseePlugin.Internal.Adapters.Droid;

/// <summary>
/// Gives <see cref="ChannelHolder"/> the status when the managed layer starts AFTER the SDK already launched (4.4): the
/// events dispatched before the delegate attached are gone, so the status is read from the SDK instead. A seed never
/// overwrites what a real lifecycle event said: once a transition event was seen, a (possibly older) seed is skipped.
/// The SDK getter is read OUTSIDE the lock: the SDK may be dispatching to us under its own lock.
/// </summary>
internal sealed class AndroidStatusSeeder
{
    private readonly ChannelHolder _holder;
    private readonly object _gate = new object();
    private bool _transitionSeen;
    private SdkStatus _lastTransition;
    private int _generation;

    public AndroidStatusSeeder(ChannelHolder holder)
    {
        _holder = holder ?? throw new ArgumentNullException(nameof(holder));
    }

    /// <summary>Test seam: runs after the "no transition yet" check and before the seed is written, where a real event can race in.</summary>
    internal Action? BetweenCheckAndWrite { get; set; }

    /// <summary>Test seam: runs after the newer transition was read and before it is re-applied, where another event can race in.</summary>
    internal Action? BeforeReapply { get; set; }

    // The constant names of com.bugsee.library.contracts.lifecycle.BugseeStatus (SDK 7.7.0). Pinned against the AAR by
    // AndroidStatusNamesPinTests in the bindings tests; deliberately NOT the lifecycle event names, which merely look alike.
    internal const string NativeLaunching = "Launching";
    internal const string NativeLaunched = "Launched";
    internal const string NativeStopping = "Stopping";
    internal const string NativeStopped = "Stopped";

    /// <summary>The Java enum constant name to the managed status; null for a name this wrapper does not know.</summary>
    public static SdkStatus? FromNativeName(string? name)
    {
        switch (name)
        {
            case NativeLaunching: return SdkStatus.Launching;
            case NativeLaunched: return SdkStatus.Launched;
            case NativeStopping: return SdkStatus.Stopping;
            case NativeStopped: return SdkStatus.Stopped;
            default: return null;
        }
    }

    /// <summary>The observer of every lifecycle event: records that a real transition happened, then feeds the holder.</summary>
    public void OnEvent(LifecycleEvent lifecycleEvent)
    {
        if (lifecycleEvent == null) throw new ArgumentNullException(nameof(lifecycleEvent));
        if (lifecycleEvent.StatusChange.HasValue)
        {
            lock (_gate)
            {
                _transitionSeen = true;
                _lastTransition = lifecycleEvent.StatusChange.Value;
                _generation++;
            }
        }
        _holder.OnLifecycle(lifecycleEvent);
    }

    /// <summary>Reads the SDK status and applies it unless a transition event already spoke (an event that races the write wins). True when applied.</summary>
    public bool Seed(IAndroidWrapperNative native)
    {
        if (native == null) throw new ArgumentNullException(nameof(native));
        string? name;
        try { name = native.GetStatusName(); }
        catch (Exception) { return false; }
        var status = FromNativeName(name);
        if (!status.HasValue) return false;
        lock (_gate)
        {
            if (_transitionSeen) return false;
        }
        BetweenCheckAndWrite?.Invoke();
        // No lock while the holder runs: applying a status flushes buffered items into the native channel.
        _holder.SetStatus(status.Value);
        // A real event may have slipped in between the check and the write: the event wins over the seed. Re-apply
        // the latest transition until no event arrived during the apply (no lock is held across SetStatus).
        while (true)
        {
            int generation;
            SdkStatus latest;
            lock (_gate)
            {
                if (!_transitionSeen) break;
                generation = _generation;
                latest = _lastTransition;
            }
            BeforeReapply?.Invoke();
            _holder.SetStatus(latest);
            lock (_gate)
            {
                if (_generation == generation) break;
            }
        }
        return true;
    }
}
