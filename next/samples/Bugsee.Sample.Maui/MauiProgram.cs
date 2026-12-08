using BugseePlugin.Maui;
using Microsoft.Maui.Hosting;

namespace SampleApp;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp() =>
        MauiApp.CreateBuilder()
            .UseMauiApp<App>()
            .UseBugsee()
            .Build();
}
