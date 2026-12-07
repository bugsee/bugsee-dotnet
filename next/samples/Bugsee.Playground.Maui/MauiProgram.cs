using Bugsee.Playground.Core;
using BugseePlayground.Scanning;
using BugseePlayground.Session;
using BugseePlugin.Maui;
using ZXing.Net.Maui.Controls;

namespace BugseePlayground;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>().UseBugsee().UseBarcodeReader();

        builder.Services.AddSingleton<IPlainStorage, PreferencesStorage>();
        builder.Services.AddSingleton<ISecretStorage, SecureStorageSecrets>();
        builder.Services.AddSingleton<IConfigStore, SplitConfigStore>();
        builder.Services.AddSingleton<IBugseeRuntime, BugseeRuntime>();
        builder.Services.AddSingleton<SessionService>();
        builder.Services.AddSingleton<IQrScanner, ZXingQrScanner>();

        // One transient page per tab, resolved by Shell (constructor injection works: add SessionService and friends to a page's constructor).
        builder.Services.AddTransient<HomePage>();
        builder.Services.AddTransient<CapturePage>();
        builder.Services.AddTransient<PrivacyPage>();
        builder.Services.AddTransient<ErrorsPage>();
        builder.Services.AddTransient<ReportsPage>();
        builder.Services.AddTransient<DataPage>();
        builder.Services.AddTransient<PerfPage>();
        builder.Services.AddTransient<SetupPage>();
        return builder.Build();
    }
}
