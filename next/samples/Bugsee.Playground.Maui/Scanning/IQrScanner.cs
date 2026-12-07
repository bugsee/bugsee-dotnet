namespace BugseePlayground.Scanning;

/// <summary>The result of one scan attempt: a payload, or the reason there is none (cancelled, permission denied, no camera).</summary>
public sealed record ScanResult(string? Payload, string? Reason)
{
    public static ScanResult Cancelled { get; } = new(null, null);
}

/// <summary>
/// Reads one QR code. Setup talks to this interface only, so it can be driven by a fake. The real one, <see cref="ZXingQrScanner"/>, shows
/// <c>ScanPage</c>; on a device without a camera <see cref="IsAvailable"/> is false and Setup hides the Scan button (paste is the way in).
/// </summary>
public interface IQrScanner
{
    bool IsAvailable { get; }

    /// <summary>Opens the scanner and returns the first payload that is a Bugsee app token QR (<c>BGSAPT:uuid</c>), or why there is none.</summary>
    Task<ScanResult> ScanAsync();
}
