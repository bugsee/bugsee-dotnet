namespace Bugsee.Playground.Core;

/// <summary>The result of one scan: a payload, or the reason there is none (cancelled, no scanner, permission denied).</summary>
public sealed record ScanResult(string? Payload, string? Reason)
{
    public static ScanResult Cancelled { get; } = new(null, null);
}

public enum QrScanFailure
{
    /// <summary>No camera (iOS simulator) or no scanner service (Android without Google Play services).</summary>
    NoScanner,
    PermissionDenied,
    /// <summary>The scanner failed to start or to read (for example the Play services scanner module could not be downloaded).</summary>
    Failed,
}

/// <summary>What one scanner invocation produced: a raw value, a cancel, or a failure. A native scanner reports exactly one of them.</summary>
public sealed record QrScanAttempt(string? Value, bool Cancelled, QrScanFailure? Failure)
{
    public static QrScanAttempt Read(string? value) => new(value, false, null);

    public static QrScanAttempt Cancel { get; } = new(null, true, null);

    public static QrScanAttempt Fail(QrScanFailure failure) => new(null, false, failure);
}

/// <summary>Turns native scanner attempts into the one result Setup uses; only an exact <c>BGSAPT:&lt;uuid&gt;</c> payload is accepted.</summary>
public static class QrScanFlow
{
    public static string MessageFor(QrScanFailure failure) => failure switch
    {
        QrScanFailure.NoScanner => "QR scanning is not available on this device. Paste the token instead.",
        QrScanFailure.PermissionDenied => "Camera permission was not granted. Paste the token instead, or allow the camera in system settings.",
        _ => "The QR scanner could not be started. Paste the token instead.",
    };

    /// <summary>
    /// Runs <paramref name="scanOnce"/> until it yields a Bugsee app token payload, a cancel or a failure. A value that is not an app token
    /// calls <paramref name="showMessage"/> with "Not a Bugsee app token" and scans again; an empty value scans again silently.
    /// </summary>
    public static async Task<ScanResult> RunAsync(Func<Task<QrScanAttempt>> scanOnce, Action<string> showMessage)
    {
        while (true)
        {
            QrScanAttempt attempt;
            try
            {
                attempt = await scanOnce().ConfigureAwait(false);
            }
            catch (Exception)
            {
                return new ScanResult(null, MessageFor(QrScanFailure.Failed));
            }
            if (attempt.Cancelled)
            {
                return ScanResult.Cancelled;
            }
            if (attempt.Failure is { } failure)
            {
                return new ScanResult(null, MessageFor(failure));
            }
            if (string.IsNullOrWhiteSpace(attempt.Value))
            {
                continue;
            }
            if (QrPayload.Parse(attempt.Value).Ok)
            {
                return new ScanResult(attempt.Value, null);
            }
            showMessage(QrPayload.NotAppTokenMessage);
        }
    }
}
