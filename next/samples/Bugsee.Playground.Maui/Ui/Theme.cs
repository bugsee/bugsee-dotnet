namespace BugseePlayground.Ui;

/// <summary>Colours and fonts shared by the controls: one light and one dark value each, applied with <c>SetAppThemeColor</c> so they follow the system theme.</summary>
public static class Theme
{
    public static readonly Color TextLight = Color.FromArgb("#1B1F23");
    public static readonly Color TextDark = Color.FromArgb("#E8EAED");
    public static readonly Color MutedLight = Color.FromArgb("#5F6B76");
    public static readonly Color MutedDark = Color.FromArgb("#9AA5B1");
    public static readonly Color SurfaceLight = Color.FromArgb("#F3F5F7");
    public static readonly Color SurfaceDark = Color.FromArgb("#23272D");
    public static readonly Color BorderLight = Color.FromArgb("#D5DAE0");
    public static readonly Color BorderDark = Color.FromArgb("#3A4048");
    public static readonly Color AccentLight = Color.FromArgb("#0B5FFF");
    public static readonly Color AccentDark = Color.FromArgb("#6EA0FF");
    public static readonly Color DangerLight = Color.FromArgb("#B42318");
    public static readonly Color DangerDark = Color.FromArgb("#FF8A80");

    /// <summary>A fixed-width font for call text and result lines.</summary>
    public static string MonoFont => DeviceInfo.Platform == DevicePlatform.Android ? "monospace" : "Menlo";

    public static Label Text(string text = "", double size = 14, FontAttributes attrs = FontAttributes.None, bool muted = false, bool mono = false)
    {
        var l = new Label { Text = text, FontSize = size, FontAttributes = attrs };
        if (mono)
        {
            l.FontFamily = MonoFont;
        }
        if (muted)
        {
            l.SetAppThemeColor(Label.TextColorProperty, MutedLight, MutedDark);
        }
        else
        {
            l.SetAppThemeColor(Label.TextColorProperty, TextLight, TextDark);
        }
        return l;
    }

    public static Border Card(View content, bool outlined = true)
    {
        var b = new Border { Content = content, Padding = new Thickness(12), StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 8 } };
        b.SetAppThemeColor(Border.BackgroundColorProperty, SurfaceLight, SurfaceDark);
        b.SetAppThemeColor(Border.StrokeProperty, outlined ? BorderLight : SurfaceLight, outlined ? BorderDark : SurfaceDark);
        return b;
    }
}
