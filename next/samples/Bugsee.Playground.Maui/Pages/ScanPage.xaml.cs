using Bugsee.Playground.Core;
using BugseePlayground.Scanning;
using ZXing.Net.Maui;

namespace BugseePlayground;

/// <summary>
/// Full-screen QR scanner. Only a payload that <see cref="QrPayload.Parse"/> accepts closes it; anything else shows "Not a Bugsee app token" and scanning continues.
/// </summary>
public partial class ScanPage : ContentPage
{
    private readonly TaskCompletionSource<ScanResult> _result = new();
    private bool _done;

    public ScanPage()
    {
        InitializeComponent();
        Reader.Options = new BarcodeReaderOptions { Formats = BarcodeFormats.TwoDimensional, AutoRotate = true, Multiple = false };
    }

    /// <summary>Completes when the page closes.</summary>
    public Task<ScanResult> Result => _result.Task;

    private void OnBarcodesDetected(object? sender, BarcodeDetectionEventArgs e)
    {
        var raw = e.Results?.FirstOrDefault()?.Value;
        if (raw == null || _done)
        {
            return;
        }
        var parsed = QrPayload.Parse(raw);
        if (parsed.Ok)
        {
            _done = true;
            MainThread.BeginInvokeOnMainThread(async () => await CloseAsync(new ScanResult(raw, null)));
        }
        else
        {
            MainThread.BeginInvokeOnMainThread(() => Message.Text = QrPayload.NotAppTokenMessage);
        }
    }

    private async void OnCancel(object? sender, EventArgs e) => await CloseAsync(ScanResult.Cancelled);

    protected override bool OnBackButtonPressed()
    {
        _ = CloseAsync(ScanResult.Cancelled);
        return true;
    }

    private async Task CloseAsync(ScanResult result)
    {
        _done = true;
        Reader.IsDetecting = false;
        _result.TrySetResult(result);
        await Navigation.PopModalAsync();
    }
}
