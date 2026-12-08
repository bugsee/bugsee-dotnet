using System;
using System.Buffers.Binary;

namespace BugseePlugin.Internal.Privacy;

/// <summary>
/// Encodes a snapshot as <c>[version, count, l, t, r, b, ...]</c> (workbook 6.1): <c>int[]</c> for Android,
/// little-endian int32 bytes (the content of an <c>NSData</c>) for iOS. Each call returns a fresh array, so a buffer
/// handed to the SDK is never rewritten. Not public API; the facade will hide it.
/// </summary>
internal static class BufferEncoder
{
    public static int[] ToInt32Array(SecureSnapshot snapshot)
    {
        if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
        var rects = snapshot.RawRects;
        var buffer = new int[2 + rects.Length * 4];
        buffer[0] = snapshot.Version;
        buffer[1] = rects.Length;
        for (var i = 0; i < rects.Length; i++)
        {
            var o = 2 + i * 4;
            buffer[o] = rects[i].Left;
            buffer[o + 1] = rects[i].Top;
            buffer[o + 2] = rects[i].Right;
            buffer[o + 3] = rects[i].Bottom;
        }
        return buffer;
    }

    public static byte[] ToLittleEndianBytes(SecureSnapshot snapshot)
    {
        var ints = ToInt32Array(snapshot);
        var bytes = new byte[ints.Length * 4];
        for (var i = 0; i < ints.Length; i++)
        {
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(i * 4, 4), ints[i]);
        }
        return bytes;
    }
}
