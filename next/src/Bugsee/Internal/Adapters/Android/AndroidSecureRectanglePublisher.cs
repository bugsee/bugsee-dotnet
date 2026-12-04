using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Privacy;
using BugseePlugin.Internal.Safety;

namespace BugseePlugin.Internal.Adapters.Droid;

/// <summary>
/// Publishes the registry's per-display union to the Java adapter (workbook 6). The SDK PULLS rectangles from the Java
/// side on its capture thread, so the managed side only pushes a new immutable buffer when the served set changed:
/// <see cref="SecureRegionRegistry.TryTakePublication"/> says "cross" for the first call per display (even when empty) and
/// afterwards only when the version moved, so an unchanged set never crosses. Android takes PHYSICAL PIXELS; the registry
/// is created with <see cref="NativeUnit.PhysicalPixels"/> and reads the geometry per display through
/// <see cref="IAndroidDisplayMetrics"/>. When the geometry cannot be read the registry serves one all-covering rectangle
/// (fail closed) and that is what is published.
/// A display's density or size can change without a rectangle write (rotation, a window change): call
/// <see cref="PublishAll"/> after such an event; the version then moves by itself.
/// </summary>
internal sealed class AndroidSecureRectanglePublisher
{
    private readonly SecureRegionRegistry _registry;
    private readonly IAndroidWrapperNative _native;
    private readonly IAndroidDisplayMetrics _displays;
    private readonly object _gate = new object();
    private readonly HashSet<int> _failed = new HashSet<int>();

    public AndroidSecureRectanglePublisher(SecureRegionRegistry registry, IAndroidWrapperNative native, IAndroidDisplayMetrics displays)
    {
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _native = native ?? throw new ArgumentNullException(nameof(native));
        _displays = displays ?? throw new ArgumentNullException(nameof(displays));
        if (registry.Unit != NativeUnit.PhysicalPixels)
        {
            throw new ArgumentException("Android takes physical pixels.", nameof(registry));
        }
    }

    /// <summary>
    /// Publishes one display if its served set changed. One thread at a time: a publication taken first is also delivered
    /// first, so an older buffer can never overwrite a newer one. If the native call throws, the registry has already
    /// counted the version as published, so the display is remembered and the NEXT call re-sends the current set; the
    /// exception then propagates (it carries nothing that is kept).
    /// </summary>
    public bool Publish(int display)
    {
        lock (_gate)
        {
            // The snapshot out of TryTakePublication is the one the registry now counts as published: send exactly it.
            var cross = _registry.TryTakePublication(display, out var snapshot);
            if (!cross && !_failed.Contains(display)) return false;

            try
            {
                _native.PublishSecureRectangles(display, BufferEncoder.ToInt32Array(snapshot));
            }
            catch (Exception)
            {
                _failed.Add(display);
                throw;
            }
            _failed.Remove(display);
            return true;
        }
    }

    /// <summary>Publishes every display the platform reports. Returns how many buffers crossed.</summary>
    public int PublishAll()
    {
        var crossed = 0;
        Exception? first = null;
        foreach (var display in _displays.DisplayIds)
        {
            try
            {
                if (Publish(display)) crossed++;
            }
            catch (Exception error)
            {
                first ??= error; // one display failing must not stop the others
            }
        }
        if (first != null) throw new InvalidOperationException(SafeError.Describe("Publishing secure rectangles", first));
        return crossed;
    }
}
