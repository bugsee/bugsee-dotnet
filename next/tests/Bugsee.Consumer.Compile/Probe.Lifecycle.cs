// Old-style customer code for the lifecycle area (module P2): the names and shapes of the previous SDK. Only CS0618 (a call to an
// obsolete member) may warn; everything else here must compile unchanged for net8.0, net8.0-android and net8.0-ios.
#pragma warning disable CS0618
using System;
using System.Threading.Tasks;
using BugseePlugin;

namespace MyApp
{
    internal static class LifecycleProbe
    {
        internal static async Task Run()
        {
            Bugsee.Launch("token");
            Bugsee.Launch("token", new AndroidLaunchOptions { MaxRecordingTime = 30, ShakeToReport = true, CrashReport = true });
            Bugsee.Launch("token", new IOSLaunchOptions { CaptureLogs = false, MonitorNetwork = true });
            Bugsee.Launch("token", AndroidLaunchOptions.GetDefaultOptions());
            Bugsee.Launch(() => new object(), "token", new AndroidLaunchOptions());
            LaunchResult result = await Bugsee.LaunchAsync("token", new AndroidLaunchOptions { VideoQuality = BugseeAndroidVideoQuality.High });
            _ = result == LaunchResult.Launched;

            await Bugsee.Stop();
            Bugsee.Relaunch(new IOSLaunchOptions());
            _ = await Bugsee.RelaunchAsync();
            bool deleted = await Bugsee.DeleteCollectedDataOnDevice();
            _ = deleted;
            _ = await Bugsee.DeleteCollectedDataOnDevice(true, false);

            Bugsee.SetLifecycleEventHandler(type =>
            {
                if (type == BugseeLifecycleEventType.Launched || type == BugseeLifecycleEventType.RelaunchedAfterCrash)
                {
                }
            });
            Bugsee.LifecycleEvent += (_, e) => _ = e.Name + e.Type + e.ReportId;
            Bugsee.StatusChanged += (_, e) => _ = e.Status == BugseeStatus.Launched || e.PreviousStatus == BugseeStatus.Stopped;
            _ = Bugsee.Status == BugseeStatus.Launched || Bugsee.IsLaunched;
            _ = await Bugsee.WaitUntilLaunchedAsync(TimeSpan.FromSeconds(5));
            _ = Bugsee.GetLaunchOptions().Count + Bugsee.GetHostLaunchOptions().Count;
            _ = Bugsee.Version.WrapperVersion + Bugsee.Version.NativeSdkVersion + Bugsee.Version.NativeSdkBuild;

            IBugsee instance = Bugsee.GetInstance();
            instance.Launch("token", new AndroidLaunchOptions());
            _ = await instance.LaunchAsync("token");
            await instance.Stop();

            var options = new AndroidLaunchOptions
            {
                FrameRate = BugseeFrameRate.Medium,
                ReportPrioritySelector = true,
                DefaultCrashPriority = BugseeSeverityLevel.High,
                DefaultBugPriority = BugseeSeverityLevel.Medium,
                ScreenshotEnabled = true,
                ViewHierarchyEnabled = true,
                WifiOnlyUpload = false,
                MaxDataSize = 100,
                MaxNetworkBodySize = 40000,
                ReportSummaryRequired = false,
                ReportDescriptionRequired = false,
                ReportEmailRequired = false,
                DetectAppExit = true,
                VideoEnabled = true,
                NotificationBarTrigger = false,
                VideoMode = BugseeAndroidVideoMode.V3,
                ServiceMode = false,
                LogLevel = BugseeLogLevel.Warning,
                Endpoint = "https://bugsee.example.test",
                CrashSignals = BugseeCrashSignals.Abrt | BugseeCrashSignals.Ill,
                CrashHandlerStrategy = BugseeCrashHandlerStrategy.Default,
                StartupHoldRelease = BugseeStartupHoldRelease.AfterFirstPublish,
            };
            options.SetCustomOption("com.bugsee.option.config.duration", 20);
            var map = options.SerializeOptions();
            options.Reset();
            _ = map.Count;

            var ios = new IOSLaunchOptions { MonitorDiskSpace = true, CaptureAVPlayer = false, KillDetection = false, Style = BugseeIosVisualStyle.Dark };
            IBugseeLaunchOptions asInterface = ios;
            asInterface.MaxRecordingTime = 10;
        }
    }
}
