using BugseePlugin.Bindings.iOS;
using BugseePlugin.Internal.Facade.Appearance;
using Foundation;
using UIKit;

namespace BugseePlugin.Internal.Facade.Core
{
    internal sealed partial class FacadeRuntime
    {
        partial void CreateAppearanceNative(ref INativeAppearance? native) => native = new BugseePlugin.Platforms.Ios.IosAppearance();
    }
}

namespace BugseePlugin.Platforms.Ios
{
    /// <summary>
    /// THIN: <c>BGSNetBridge.SetAppearanceValue / GetAppearanceValue</c> by <c>BugseeTheme</c> property name (the name table's iOS key). The
    /// glue does the bounded synchronous main-thread hop and rejects a name that is not a report or feedback property (false).
    /// </summary>
    internal sealed class IosAppearance : INativeAppearance
    {
        public bool SetColor(string key, int? argb)
        {
            if (!argb.HasValue)
            {
                return BGSNetBridge.SetAppearanceValue(null, key);
            }
            var (r, g, b, a) = ArgbConversion.ToUnit(argb.Value);
            return BGSNetBridge.SetAppearanceValue(UIColor.FromRGBA((nfloat)r, (nfloat)g, (nfloat)b, (nfloat)a), key);
        }

        public int? GetColor(string key)
        {
            if (BGSNetBridge.GetAppearanceValue(key) is UIColor color)
            {
                color.GetRGBA(out var r, out var g, out var b, out var a);
                return ArgbConversion.FromUnit((double)r, (double)g, (double)b, (double)a);
            }
            return null;
        }

        public bool SetString(string key, string? value) => BGSNetBridge.SetAppearanceValue(value == null ? null : new NSString(value), key);

        public string? GetString(string key)
        {
            string? text = BGSNetBridge.GetAppearanceValue(key) as NSString;
            return text;
        }
    }
}
