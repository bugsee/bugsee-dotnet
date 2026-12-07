namespace BugseePlayground.Scanning;

/// <summary>Whether the device has a camera at all. iOS simulators have none; Android emulators usually have a virtual one.</summary>
public static class CameraAvailability
{
    public static bool HasCamera
    {
        get
        {
#if ANDROID
            return Android.App.Application.Context.PackageManager?.HasSystemFeature(Android.Content.PM.PackageManager.FeatureCameraAny) ?? false;
#elif IOS
            return AVFoundation.AVCaptureDevice.GetDefaultDevice(AVFoundation.AVMediaTypes.Video) != null;
#else
            return false;
#endif
        }
    }
}
