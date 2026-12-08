using AVFoundation;
using Bugsee.Playground.Core;
using CoreGraphics;
using Foundation;
using UIKit;

namespace BugseePlayground.Scanning;

// AVFoundation: AVCaptureMetadataOutput with the QR type, shown full screen over the root controller. NSCameraUsageDescription is in Info.plist.
public sealed partial class QrScanner
{
    private static partial bool PlatformAvailable() => AVCaptureDevice.GetDefaultDevice(AVMediaTypes.Video) != null;

    private static async partial Task<QrScanAttempt> ScanOnceAsync()
    {
        var status = AVCaptureDevice.GetAuthorizationStatus(AVAuthorizationMediaType.Video);
        if (status == AVAuthorizationStatus.NotDetermined)
        {
            var granted = await AVCaptureDevice.RequestAccessForMediaTypeAsync(AVAuthorizationMediaType.Video);
            status = granted ? AVAuthorizationStatus.Authorized : AVAuthorizationStatus.Denied;
        }
        if (status != AVAuthorizationStatus.Authorized)
        {
            return QrScanAttempt.Fail(QrScanFailure.PermissionDenied);
        }
        var tcs = new TaskCompletionSource<QrScanAttempt>();
        MainThread.BeginInvokeOnMainThread(() =>
        {
            var host = Platform.GetCurrentUIViewController();
            if (host == null)
            {
                tcs.TrySetResult(QrScanAttempt.Fail(QrScanFailure.Failed));
                return;
            }
            var scanner = new ScannerController(tcs);
            scanner.ModalPresentationStyle = UIModalPresentationStyle.FullScreen;
            host.PresentViewController(scanner, true, null);
        });
        return await tcs.Task;
    }

    // The scanner screen is its own controller, so the message of a foreign code is shown in a label on it: the flow reopens the scanner for the next try.
    private static partial void ShowRejected(string message) => ScannerController.PendingMessage = message;

    private sealed class ScannerController : UIViewController
    {
        public static string? PendingMessage;

        private readonly TaskCompletionSource<QrScanAttempt> _result;
        private readonly AVCaptureSession _session = new();
        private AVCaptureVideoPreviewLayer? _preview;
        private bool _done;

        public ScannerController(TaskCompletionSource<QrScanAttempt> result) => _result = result;

        public override void ViewDidLoad()
        {
            base.ViewDidLoad();
            View!.BackgroundColor = UIColor.Black;
            var device = AVCaptureDevice.GetDefaultDevice(AVMediaTypes.Video);
            var input = device == null ? null : AVCaptureDeviceInput.FromDevice(device, out _);
            var output = new AVCaptureMetadataOutput();
            if (input == null || !_session.CanAddInput(input) || !_session.CanAddOutput(output))
            {
                Finish(QrScanAttempt.Fail(QrScanFailure.Failed));
                return;
            }
            _session.AddInput(input);
            _session.AddOutput(output);
            output.SetDelegate(new MetadataDelegate(this), CoreFoundation.DispatchQueue.MainQueue);
            output.MetadataObjectTypes = AVMetadataObjectType.QRCode;
            _preview = new AVCaptureVideoPreviewLayer(_session) { VideoGravity = AVLayerVideoGravity.ResizeAspectFill };
            View.Layer.AddSublayer(_preview);

            var label = new UILabel
            {
                Text = PendingMessage ?? "Point the camera at the app token QR code from the Bugsee dashboard.",
                TextColor = UIColor.White,
                BackgroundColor = UIColor.FromWhiteAlpha(0, 0.6f),
                Lines = 0,
                TextAlignment = UITextAlignment.Center,
                TranslatesAutoresizingMaskIntoConstraints = false,
            };
            PendingMessage = null;
            var cancel = UIButton.FromType(UIButtonType.System);
            cancel.SetTitle("Cancel", UIControlState.Normal);
            cancel.SetTitleColor(UIColor.White, UIControlState.Normal);
            cancel.TranslatesAutoresizingMaskIntoConstraints = false;
            cancel.TouchUpInside += (_, _) => Finish(QrScanAttempt.Cancel);
            View.AddSubview(label);
            View.AddSubview(cancel);
            NSLayoutConstraint.ActivateConstraints(new[]
            {
                label.LeadingAnchor.ConstraintEqualTo(View.SafeAreaLayoutGuide.LeadingAnchor, 16),
                label.TrailingAnchor.ConstraintEqualTo(View.SafeAreaLayoutGuide.TrailingAnchor, -16),
                label.TopAnchor.ConstraintEqualTo(View.SafeAreaLayoutGuide.TopAnchor, 16),
                cancel.CenterXAnchor.ConstraintEqualTo(View.CenterXAnchor),
                cancel.BottomAnchor.ConstraintEqualTo(View.SafeAreaLayoutGuide.BottomAnchor, -16),
            });
            Task.Run(_session.StartRunning);
        }

        public override void ViewDidLayoutSubviews()
        {
            base.ViewDidLayoutSubviews();
            if (_preview != null)
            {
                _preview.Frame = View!.Bounds;
            }
        }

        public void Detected(string? value) => Finish(QrScanAttempt.Read(value));

        private void Finish(QrScanAttempt attempt)
        {
            if (_done)
            {
                return;
            }
            _done = true;
            if (_session.Running)
            {
                _session.StopRunning();
            }
            DismissViewController(true, () => _result.TrySetResult(attempt));
        }

        private sealed class MetadataDelegate : AVCaptureMetadataOutputObjectsDelegate
        {
            private readonly ScannerController _owner;

            public MetadataDelegate(ScannerController owner) => _owner = owner;

            public override void DidOutputMetadataObjects(AVCaptureMetadataOutput captureOutput, AVMetadataObject[] metadataObjects, AVCaptureConnection connection)
            {
                var code = metadataObjects.OfType<AVMetadataMachineReadableCodeObject>().FirstOrDefault();
                if (code?.StringValue != null)
                {
                    _owner.Detected(code.StringValue);
                }
            }
        }
    }
}
