using Android.Gms.Common;
using Android.Gms.Tasks;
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
            // Not AsAsync: on a closed scanner it throws ArgumentNullException on a Java callback thread, which ends the app.
            var listener = new ScanListener();
            scanner.StartScan().AddOnSuccessListener(listener).AddOnFailureListener(listener).AddOnCanceledListener(listener);
            return await listener.Result.Task;
        }
        catch (Exception)
        {
            return QrScanAttempt.Fail(QrScanFailure.Failed);
        }
    }

    private sealed class ScanListener : Java.Lang.Object, IOnSuccessListener, IOnFailureListener, IOnCanceledListener
    {
        public TaskCompletionSource<QrScanAttempt> Result { get; } = new();

        public void OnSuccess(Java.Lang.Object? result) => Result.TrySetResult(QrScanAttempt.Read((result as Barcode)?.RawValue));

        public void OnCanceled() => Result.TrySetResult(QrScanAttempt.Cancel);

        // A closed scanner UI is reported as a failure that says "cancel" by some Play services versions.
        public void OnFailure(Java.Lang.Exception e)
            => Result.TrySetResult(e.Message?.Contains("cancel", StringComparison.OrdinalIgnoreCase) == true ? QrScanAttempt.Cancel : QrScanAttempt.Fail(QrScanFailure.Failed));
    }

    private static partial void ShowRejected(string message)
        => MainThread.BeginInvokeOnMainThread(() => Toast.MakeText(Android.App.Application.Context, message, ToastLength.Long)?.Show());
}
