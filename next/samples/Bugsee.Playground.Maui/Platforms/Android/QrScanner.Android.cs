using Android.Gms.Common;
using Android.Gms.Extensions;
using Android.Widget;
using Bugsee.Playground.Core;
using Xamarin.Google.MLKit.Vision.Barcode.Common;
using Xamarin.Google.MLKit.Vision.CodeScanner;

namespace BugseePlayground.Scanning;

// Google code scanner (Google Play services, GmsBarcodeScanning): its own full-screen UI, no CAMERA permission needed in this app.
public sealed partial class QrScanner
{
    private static partial bool PlatformAvailable()
        => GoogleApiAvailability.Instance.IsGooglePlayServicesAvailable(Android.App.Application.Context) == ConnectionResult.Success;

    private static async partial Task<QrScanAttempt> ScanOnceAsync()
    {
        try
        {
            var options = new GmsBarcodeScannerOptions.Builder()
                .SetBarcodeFormats(Barcode.FormatQrCode)
                .Build();
            var scanner = GmsBarcodeScanning.GetClient(Platform.CurrentActivity ?? Android.App.Application.Context, options);
            var barcode = (Barcode?)await scanner.StartScan().AsAsync<Java.Lang.Object>();
            return QrScanAttempt.Read(barcode?.RawValue);
        }
        catch (Exception e) when (IsCancel(e))
        {
            return QrScanAttempt.Cancel;
        }
        catch (Exception)
        {
            return QrScanAttempt.Fail(QrScanFailure.Failed);
        }
    }

    // The scanner reports a closed UI as a canceled task or as a Java exception that says "cancel" (CODE_SCANNER_CANCELLED).
    private static bool IsCancel(Exception e)
        => e is OperationCanceledException || (e.Message?.Contains("cancel", StringComparison.OrdinalIgnoreCase) ?? false);

    private static partial void ShowRejected(string message)
        => MainThread.BeginInvokeOnMainThread(() => Toast.MakeText(Android.App.Application.Context, message, ToastLength.Long)?.Show());
}
