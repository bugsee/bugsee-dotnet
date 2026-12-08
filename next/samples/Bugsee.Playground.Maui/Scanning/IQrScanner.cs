using Bugsee.Playground.Core;

namespace BugseePlayground.Scanning;

/// <summary>
/// Reads one QR code. Setup talks to this interface only, so it can be driven by a fake. The real ones are platform classes
/// (<c>QrScanner</c> in Platforms/Android: Google code scanner; Platforms/iOS: AVFoundation). When <see cref="IsAvailable"/> is false Setup hides the Scan
/// button and paste is the way in. The result handling (only <c>BGSAPT:uuid</c> is accepted) lives in <see cref="QrScanFlow"/> in Core.
/// </summary>
public interface IQrScanner
{
    bool IsAvailable { get; }

    /// <summary>Opens the scanner and returns the first payload that is a Bugsee app token QR (<c>BGSAPT:uuid</c>), or why there is none.</summary>
    Task<ScanResult> ScanAsync();
}
