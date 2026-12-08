using System.IO;
using BugseePlugin.Internal.Reports;
using Xunit;

namespace BugseePlugin.Tests.Reports;

public class AttachmentLimiterTests
{
    [Fact]
    public void LimitsAreThreeMegabytesAndFive()
    {
        Assert.Equal(5, AttachmentLimiter.MaxAttachments);
        Assert.Equal(3 * 1024 * 1024, AttachmentLimiter.MaxBytes);
    }

    [Fact]
    public void ExactlyTheCapIsAcceptedOneByteMoreIsRefusedAsAResultNotAnException()
    {
        var limiter = new AttachmentLimiter();
        using var ok = limiter.TryReserve(AttachmentLimiter.MaxBytes, out var r1);
        Assert.NotNull(ok);
        Assert.Equal(AttachmentRefusal.None, r1);

        var refused = limiter.TryReserve(AttachmentLimiter.MaxBytes + 1, out var r2);
        Assert.Null(refused);
        Assert.Equal(AttachmentRefusal.TooLarge, r2);
    }

    [Fact]
    public void SixthAttachmentIsRefused()
    {
        var limiter = new AttachmentLimiter();
        for (var i = 0; i < 5; i++)
        {
            limiter.TryReserve(10, out _)!.Commit();
        }
        Assert.Null(limiter.TryReserve(10, out var refusal));
        Assert.Equal(AttachmentRefusal.CountExceeded, refusal);
        Assert.Equal(5, limiter.Count);
    }

    [Fact]
    public void PreExistingAttachmentsCountTowardsTheCap()
    {
        var limiter = new AttachmentLimiter(alreadyAttached: 5);
        Assert.Null(limiter.TryReserve(1, out var refusal));
        Assert.Equal(AttachmentRefusal.CountExceeded, refusal);
    }

    [Fact]
    public void ARefusedOrDisposedReservationGivesTheSlotBack()
    {
        var limiter = new AttachmentLimiter();
        for (var i = 0; i < 4; i++) limiter.TryReserve(1, out _)!.Commit();
        var last = limiter.TryReserve(1, out _)!;
        Assert.Equal(5, limiter.Count);
        last.Dispose(); // the native SDK returned null for it
        Assert.Equal(4, limiter.Count);
        Assert.NotNull(limiter.TryReserve(1, out _));
    }

    [Fact]
    public void CommittedReservationKeepsItsSlotWhenDisposed()
    {
        var limiter = new AttachmentLimiter();
        using (var r = limiter.TryReserve(1, out _)!)
        {
            r.Commit();
        }
        Assert.Equal(1, limiter.Count);
    }

    [Fact]
    public void NegativeSizeIsRefused()
    {
        Assert.Null(new AttachmentLimiter().TryReserve(-1, out var refusal));
        Assert.Equal(AttachmentRefusal.SizeUnknown, refusal);
    }

    [Fact]
    public void AFileThatGrowsAfterTheReservationCannotExceedTheCap()
    {
        // The native SDK reads the path later (at submit); a log still being written must not bypass the cap.
        var dir = Path.Combine(Path.GetTempPath(), "bugsee-attach-" + System.Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "growing.log");
        File.WriteAllBytes(path, new byte[16]);
        try
        {
            var reservation = new AttachmentLimiter().TryReserveFile(path, dir, out var refusal);
            Assert.Equal(AttachmentRefusal.None, refusal);
            using (var grow = new FileStream(path, FileMode.Append))
            {
                grow.Write(new byte[AttachmentLimiter.MaxBytes + 1]);
            }
            Assert.Equal(16, new FileInfo(reservation!.Path!).Length);
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void FileVariantMeasuresTheFileAndNeverThrowsForMissingOrBadPaths()
    {
        var dir = NewDir();
        var path = Path.Combine(dir, "a.bin");
        File.WriteAllBytes(path, new byte[16]);
        try
        {
            var limiter = new AttachmentLimiter();
            Assert.NotNull(limiter.TryReserveFile(path, dir, out var ok));
            Assert.Equal(AttachmentRefusal.None, ok);

            Assert.Null(limiter.TryReserveFile(path + ".missing", dir, out var missing));
            Assert.Equal(AttachmentRefusal.FileMissing, missing);

            Assert.Null(limiter.TryReserveFile("\0bad", dir, out var bad));
            Assert.NotEqual(AttachmentRefusal.None, bad);

            Assert.Null(limiter.TryReserveFile(path, Path.Combine(dir, "no-such-dir"), out var noDir));
            Assert.Equal(AttachmentRefusal.SizeUnknown, noDir);
            Assert.Equal(1, limiter.Count); // the failed copy gave its slot back
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void AFileOverTheCapIsRefusedAndLeavesNoSnapshot()
    {
        var dir = NewDir();
        var path = Path.Combine(dir, "big.bin");
        File.WriteAllBytes(path, new byte[AttachmentLimiter.MaxBytes + 1]);
        try
        {
            var limiter = new AttachmentLimiter();
            Assert.Null(limiter.TryReserveFile(path, dir, out var refusal));
            Assert.Equal(AttachmentRefusal.TooLarge, refusal);
            Assert.Equal(0, limiter.Count);
            Assert.Single(Directory.GetFiles(dir));
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void AnUncommittedFileReservationDeletesItsSnapshotACommittedOneKeepsIt()
    {
        var dir = NewDir();
        var path = Path.Combine(dir, "a.bin");
        File.WriteAllBytes(path, new byte[16]);
        try
        {
            var limiter = new AttachmentLimiter();
            var refused = limiter.TryReserveFile(path, dir, out _)!;
            Assert.NotEqual(path, refused.Path);
            refused.Dispose(); // the native add returned null
            Assert.False(File.Exists(refused.Path));
            Assert.Equal(0, limiter.Count);

            var added = limiter.TryReserveFile(path, dir, out _)!;
            added.Commit(); // the native SDK took the snapshot over (move = true)
            added.Dispose();
            Assert.True(File.Exists(added.Path));
            Assert.Equal(1, limiter.Count);
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    private static string NewDir()
    {
        var dir = Path.Combine(Path.GetTempPath(), "bugsee-attach-" + System.Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }
}
