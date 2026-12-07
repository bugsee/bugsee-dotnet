using Bugsee.Playground.Core;

namespace BugseePlayground.Scanning;

/// <summary>Scans with ZXing.Net.Maui through <see cref="ScanPage"/>, shown as a modal page.</summary>
public sealed class ZXingQrScanner : IQrScanner
{
    public bool IsAvailable => CameraAvailability.HasCamera;

    public async Task<ScanResult> ScanAsync()
    {
        if (!IsAvailable)
        {
            return new ScanResult(null, "This device has no camera. Paste the token instead.");
        }
        PermissionStatus status;
        try
        {
            status = await Permissions.RequestAsync<Permissions.Camera>();
        }
        catch (Exception e)
        {
            return new ScanResult(null, $"Camera permission could not be requested ({e.GetType().Name}). Paste the token instead.");
        }
        if (status != PermissionStatus.Granted)
        {
            return new ScanResult(null, "Camera permission was not granted. Paste the token instead, or allow the camera in system settings.");
        }
        var host = Application.Current?.MainPage;
        if (host == null)
        {
            return ScanResult.Cancelled;
        }
        var page = new ScanPage();
        await host.Navigation.PushModalAsync(page);
        return await page.Result;
    }
}
