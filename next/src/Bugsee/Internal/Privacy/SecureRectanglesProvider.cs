using System;

namespace BugseePlugin.Internal.Privacy;

/// <summary>
/// What a platform wrapper calls from <c>getSecureRectangles(display)</c> (Android) / <c>secureRectanglesForDisplay:</c>
/// (iOS). It holds only a REFERENCE to the registry, so replacing the wrapper object mid-session (identity refinement,
/// 6.4.2) cannot lose a rectangle: build a new provider over the same registry. Every call returns a fresh buffer.
/// Not public API; the facade will hide it.
/// </summary>
internal sealed class SecureRectanglesProvider
{
    private readonly SecureRegionRegistry _registry;

    public SecureRectanglesProvider(SecureRegionRegistry registry)
    {
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
    }

    /// <summary>Android: the <c>int[]</c> buffer for a display.</summary>
    public int[] GetAndroidBuffer(int display) => BufferEncoder.ToInt32Array(_registry.GetSnapshot(display));

    /// <summary>iOS: the bytes of the <c>NSData</c> for a display.</summary>
    public byte[] GetIosBuffer(int display) => BufferEncoder.ToLittleEndianBytes(_registry.GetSnapshot(display));
}
