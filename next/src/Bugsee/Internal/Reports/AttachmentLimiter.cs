using System;
using System.IO;

namespace BugseePlugin.Internal.Reports;

internal enum AttachmentRefusal
{
    None = 0,
    /// <summary>The report already holds the maximum number of attachments.</summary>
    CountExceeded,
    /// <summary>The attachment is larger than the per-attachment cap.</summary>
    TooLarge,
    /// <summary>The path does not name an existing file.</summary>
    FileMissing,
    /// <summary>The size could not be determined (negative or unreadable).</summary>
    SizeUnknown,
}

/// <summary>
/// A claim on one attachment slot. Call <see cref="Commit"/> once the native add returned non-null; disposing an
/// uncommitted reservation gives the slot back (the native SDK refused, or the add threw).
/// </summary>
internal sealed class AttachmentReservation : IDisposable
{
    private readonly AttachmentLimiter _owner;
    private int _state; // 0 pending, 1 committed, 2 released

    internal AttachmentReservation(AttachmentLimiter owner) => _owner = owner;

    public void Commit() => System.Threading.Interlocked.CompareExchange(ref _state, 1, 0);

    public void Dispose()
    {
        if (System.Threading.Interlocked.CompareExchange(ref _state, 2, 0) == 0)
        {
            _owner.Release();
        }
    }
}

/// <summary>
/// Client-side attachment limits (workbook 8.3.3, 8.4.6): 3 MB per attachment and 5 per report. Android 7.7.0 (#867) and iOS 7.2.0
/// (#354) enforce the same 5 / 3 MB themselves (7.6.1 / 7.1.0 did not: 1000 and no size cap), so on the pinned SDKs this limiter and the
/// SDK agree; it stays because the Android floor is 7.5.0, because a refusal here is a result in one place and not a logged drop
/// (iOS drops silently apart from a console line, an Android stream is cut off), and so a slot is returned when the SDK refuses.
/// A refusal is a result, never an exception: the proxy surfaces it as null like the SDKs do. The limiter is
/// per report; it holds a counter only. "3 MB" is 3 * 1024 * 1024 bytes: decided, and it is the constant the unreleased SDK changes use
/// (Android #867 MAX_ATTACHMENT_BYTES, iOS #354 "3,145,728 bytes"). A file of exactly that size is accepted.
/// Not public API; the facade will hide it.
/// </summary>
internal sealed class AttachmentLimiter
{
    public const int MaxAttachments = 5;
    public const long MaxBytes = 3L * 1024 * 1024;

    private readonly object _gate = new();
    private int _count;

    /// <param name="alreadyAttached">Attachments the report holds already (for example added natively before).</param>
    public AttachmentLimiter(int alreadyAttached = 0)
    {
        if (alreadyAttached < 0) throw new ArgumentOutOfRangeException(nameof(alreadyAttached));
        _count = alreadyAttached;
    }

    public int Count
    {
        get
        {
            lock (_gate)
            {
                return _count;
            }
        }
    }

    /// <summary>Reserves a slot for an attachment of the given size; null (with the reason) when refused.</summary>
    public AttachmentReservation? TryReserve(long sizeBytes, out AttachmentRefusal refusal)
    {
        if (sizeBytes < 0)
        {
            refusal = AttachmentRefusal.SizeUnknown;
            return null;
        }
        if (sizeBytes > MaxBytes)
        {
            refusal = AttachmentRefusal.TooLarge;
            return null;
        }
        lock (_gate)
        {
            if (_count >= MaxAttachments)
            {
                refusal = AttachmentRefusal.CountExceeded;
                return null;
            }
            _count++;
        }
        refusal = AttachmentRefusal.None;
        return new AttachmentReservation(this);
    }

    /// <summary>Same as <see cref="TryReserve"/> for a file, measuring it first. Never throws for IO problems.</summary>
    public AttachmentReservation? TryReserveFile(string path, out AttachmentRefusal refusal)
    {
        long size;
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists)
            {
                refusal = AttachmentRefusal.FileMissing;
                return null;
            }
            size = info.Length;
        }
        catch (Exception)
        {
            refusal = AttachmentRefusal.SizeUnknown;
            return null;
        }
        return TryReserve(size, out refusal);
    }

    internal void Release()
    {
        lock (_gate)
        {
            if (_count > 0)
            {
                _count--;
            }
        }
    }
}
