using UIKit;

namespace SampleApp;

public class Program
{
    static void Main(string[] args)
    {
        // xcrun simctl launch booted com.bugsee.sample.maui --scenario smoke --endpoint http://127.0.0.1:8196
        var all = System.Environment.GetCommandLineArgs();
        LaunchConfig.Current = LaunchConfig.FromEnvironment();
        System.Console.WriteLine("sample launch config: scenario=" + LaunchConfig.Current.Scenario + " args=" + string.Join(" ", all));
        UIApplication.Main(args, null, typeof(AppDelegate));
    }
}
