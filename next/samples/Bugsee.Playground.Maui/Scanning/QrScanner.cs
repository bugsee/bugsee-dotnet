using Bugsee.Playground.Core;

namespace BugseePlayground.Scanning;

/// <summary>
/// The QR scanner of the app. The native part is one partial method per platform (Platforms/Android: Google code scanner, Platforms/iOS: AVFoundation);
/// what to do with a read value is <see cref="QrScanFlow"/> (Core, tested). A value that is not an app token shows the fixed message in the scanner
/// (iOS) or in a toast (Android) and the scanner reopens.
/// </summary>
public sealed partial class QrScanner : IQrScanner
{
    public bool IsAvailable => PlatformAvailable();

    public Task<ScanResult> ScanAsync()
    {
        if (!IsAvailable)
        {
            return Task.FromResult(new ScanResult(null, QrScanFlow.MessageFor(QrScanFailure.NoScanner)));
        }
        return QrScanFlow.RunAsync(ScanOnceAsync, ShowRejected);
    }

    private static partial bool PlatformAvailable();

    private static partial Task<QrScanAttempt> ScanOnceAsync();

    private static partial void ShowRejected(string message);
}
