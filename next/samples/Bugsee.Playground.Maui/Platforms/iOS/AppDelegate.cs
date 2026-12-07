using Foundation;
using UIKit;

namespace BugseePlayground;

/// <summary>
/// iOS 27 stops launching apps that do not adopt the UIScene lifecycle (UIKit traps in ___UIApplicationEvaluateRuntimeIssueForNoSceneLifecycleAdoption,
/// found on an iPhone 16 Pro running 27.2.1). MAUI 8 only ships the scene delegate base class: the app declares the scene manifest (Info.plist) and a delegate
/// that inherits MauiUISceneDelegate, which creates the window. Scaffolding copied from the verification sample.
/// </summary>
[Register("AppDelegate")]
public class AppDelegate : MauiUIApplicationDelegate
{
    protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();

    public override UISceneConfiguration GetConfiguration(UIApplication application, UISceneSession connectingSceneSession, UISceneConnectionOptions options)
    {
        var c = base.GetConfiguration(application, connectingSceneSession, options);
        c.DelegateType = typeof(SceneDelegate);
        return c;
    }
}

[Register("SceneDelegate")]
public class SceneDelegate : MauiUISceneDelegate
{
}
