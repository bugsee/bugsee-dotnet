using System.Collections.Generic;
using Android.App;
using Android.Content.PM;
using Android.OS;

namespace SampleApp;

[Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, Exported = true, LaunchMode = LaunchMode.SingleTop,
    ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
public class MainActivity : MauiAppCompatActivity
{
    /// <summary>adb shell am start -n com.bugsee.sample.maui/crc64....MainActivity --es scenario smoke --es endpoint http://10.0.2.2:8196 --es nonce abc</summary>
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        var pairs = new List<KeyValuePair<string, string?>>();
        var extras = Intent?.Extras;
        if (extras != null)
        {
            foreach (var key in new[] { "scenario", "endpoint", "nonce", "signal", "crash-signals" })
            {
                pairs.Add(new KeyValuePair<string, string?>(key, extras.GetString(key)));
            }
        }
        LaunchConfig.Current = LaunchConfig.FromPairs(pairs);
        base.OnCreate(savedInstanceState);
    }
}
