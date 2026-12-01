using UIKit;

namespace SampleApp;

public class Program
{
    static void Main(string[] args)
    {
        // xcrun simctl launch booted com.bugsee.sample.maui --scenario smoke --endpoint http://127.0.0.1:8196
        LaunchConfig.Current = LaunchConfig.FromArgs(args);
        UIApplication.Main(args, null, typeof(AppDelegate));
    }
}
