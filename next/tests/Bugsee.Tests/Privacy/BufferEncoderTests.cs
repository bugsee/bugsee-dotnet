using System;
using System.Linq;
using BugseePlugin.Internal.Privacy;
using Xunit;

namespace BugseePlugin.Tests.Privacy;

public class BufferEncoderTests
{
    private static SecureSnapshot Snapshot(params SecureRect[] rects)
    {
        var registry = new SecureRegionRegistry(NativeUnit.Points, new FakeDisplayMetrics(1000, 2000, 1.0));
        var lane = registry.ClaimLane("main");
        registry.SetOrigin(lane, 0, 0);
        registry.Update(lane, "o", 0, rects);
        return registry.GetSnapshot(0);
    }

    [Fact]
    public void AndroidLayoutIsVersionCountThenRectangles()
    {
        var s = Snapshot(new SecureRect(1, 2, 3, 4), new SecureRect(5, 6, 7, 8));
        var buffer = BufferEncoder.ToInt32Array(s);
        Assert.Equal(new[] { s.Version, 2, 1, 2, 3, 4, 5, 6, 7, 8 }, buffer);
    }

    [Fact]
    public void EmptySnapshotIsVersionAndZeroCount()
    {
        var s = Snapshot();
        Assert.Equal(new[] { s.Version, 0 }, BufferEncoder.ToInt32Array(s));
    }

    [Fact]
    public void IosBytesAreLittleEndianInt32OfTheSameLayout()
    {
        var s = Snapshot(new SecureRect(1, 2, 3, 258));
        var bytes = BufferEncoder.ToLittleEndianBytes(s);
        Assert.Equal(6 * 4, bytes.Length);
        Assert.Equal(new byte[] { (byte)s.Version, 0, 0, 0 }, bytes.Take(4).ToArray());
        Assert.Equal(new byte[] { 1, 0, 0, 0 }, bytes.Skip(4).Take(4).ToArray()); // count
        // bottom = 258 = 0x0102 -> 02 01 00 00 (little endian)
        Assert.Equal(new byte[] { 2, 1, 0, 0 }, bytes.Skip(20).Take(4).ToArray());
        // Platform independent: matches the int[] layout read back little-endian.
        var ints = BufferEncoder.ToInt32Array(s);
        for (var i = 0; i < ints.Length; i++)
        {
            Assert.Equal(ints[i], BitConverter.ToInt32(BitConverter.IsLittleEndian ? bytes.Skip(i * 4).Take(4).ToArray() : bytes.Skip(i * 4).Take(4).Reverse().ToArray(), 0));
        }
    }

    [Fact]
    public void EachCallReturnsAFreshBufferSoAHandedOutBufferIsNeverRewritten()
    {
        var s = Snapshot(new SecureRect(1, 2, 3, 4));
        var first = BufferEncoder.ToInt32Array(s);
        first[2] = 999; // a consumer scribbling on its copy
        Assert.Equal(1, BufferEncoder.ToInt32Array(s)[2]);
        Assert.NotSame(BufferEncoder.ToInt32Array(s), BufferEncoder.ToInt32Array(s));
    }
}
