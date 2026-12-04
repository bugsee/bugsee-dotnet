using System;
using System.Threading;
using BugseePlugin.Internal.Privacy;

namespace BugseePlugin.Internal.Adapters.Ios
{
    /// <summary>
    /// iOS display metrics for the secure-rectangle registry: the screen in POINTS (iOS takes points, so the registry's
    /// density is carried but never applied, <see cref="NativeUnit.Points"/>).
    /// UIKit is main-thread only, and the SDK asks for rectangles on main (BugseeSPI.h: "currently the main thread"), so:
    /// on main the screen is read and cached; off main the CACHED value is returned and nothing ever blocks waiting for
    /// main. With no cache yet the call throws a fixed message, and the registry then fails CLOSED (covers the whole
    /// screen), never open (6.6.3).
    /// </summary>
    internal sealed class IosDisplayMetrics : IDisplayMetrics
    {
        private readonly IIosScreenProbe _probe;
        private readonly IIosMainThread _main;
        private sealed class Measured { public Measured(DisplayGeometry g) { Geometry = g; } public DisplayGeometry Geometry { get; } }

        private Measured? _cached;

        public IosDisplayMetrics(IIosScreenProbe probe, IIosMainThread main)
        {
            _probe = probe ?? throw new ArgumentNullException(nameof(probe));
            _main = main ?? throw new ArgumentNullException(nameof(main));
        }

        /// <summary>Reads the screen now when on main, else asks main to do it later (asynchronously, no wait).</summary>
        public void Prime()
        {
            if (_main.IsMain) Refresh();
            else _main.Post(() => Refresh());
        }

        public DisplayGeometry GetGeometry(int displayId)
        {
            if (displayId != 0)
            {
                // iOS records the default display only (BugseeSPI.h).
                throw new InvalidOperationException("Only the default display is measured on iOS.");
            }
            if (_main.IsMain) Refresh();
            var cached = Volatile.Read(ref _cached);
            if (cached != null) return cached.Geometry;
            throw new InvalidOperationException("The screen has not been measured yet.");
        }

        private bool Refresh()
        {
            try
            {
                if (_probe.TryRead(out var geometry))
                {
                    Volatile.Write(ref _cached, new Measured(geometry));
                    return true;
                }
            }
            catch (Exception)
            {
                // a failing probe leaves the previous measurement
            }
            return false;
        }
    }

    /// <summary>
    /// The managed answer to the SDK's <c>secureRectanglesForDisplay:</c>. Always a buffer built from the registry's current
    /// snapshot (little-endian int32 <c>[version, count, l,t,r,b...]</c> in POINTS, rounded outward, fresh array per call:
    /// never reused across threads). The version moves only when the set changes, which is what lets the SDK skip an
    /// unchanged set; an empty set is still a buffer with count 0. Failure answers <see cref="SecureRectanglesAnswer.KeepPrevious"/>
    /// (the glue turns that into the NSNull the SDK reads as "keep the previous set"), NEVER nil: nil would clear every
    /// secure area. Not <see cref="SecureRegionRegistry.TryTakePublication"/>: that one answers "nothing new" for an unchanged
    /// set, and a pull API that is asked once per frame must still answer, or a re-launched SDK would never learn the set.
    /// </summary>
    internal sealed class IosSecureRectanglesBridge
    {
        private readonly Func<int, byte[]> _buffer;
        private long _failures;

        public IosSecureRectanglesBridge(SecureRegionRegistry registry)
            : this(Provider(registry))
        {
        }

        /// <summary>The seam for tests: any source of buffers, the real one being the registry's iOS encoding.</summary>
        internal IosSecureRectanglesBridge(Func<int, byte[]> buffer)
        {
            _buffer = buffer ?? throw new ArgumentNullException(nameof(buffer));
        }

        private static Func<int, byte[]> Provider(SecureRegionRegistry registry)
        {
            if (registry == null) throw new ArgumentNullException(nameof(registry));
            if (registry.Unit != NativeUnit.Points)
            {
                throw new ArgumentException("The iOS registry must be in points.", nameof(registry));
            }
            return new SecureRectanglesProvider(registry).GetIosBuffer;
        }

        public long FailureCount => Interlocked.Read(ref _failures);

        public SecureRectanglesAnswer Get(int display)
        {
            try
            {
                return SecureRectanglesAnswer.WithData(_buffer(display));
            }
            catch (Exception)
            {
                Interlocked.Increment(ref _failures);
                return SecureRectanglesAnswer.KeepPrevious();
            }
        }
    }
}
