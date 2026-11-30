using BugseePlugin.Internal.Facade.Appearance;
using NativeBugsee = Com.Bugsee.Library.Bugsee;

namespace BugseePlugin.Internal.Facade.Core
{
    internal sealed partial class FacadeRuntime
    {
        partial void CreateAppearanceNative(ref INativeAppearance? native) => native = new BugseePlugin.Platforms.Droid.AndroidAppearance();
    }
}

namespace BugseePlugin.Platforms.Droid
{
    /// <summary>
    /// THIN: <c>Bugsee.getAppearance()</c> (keys <c>Report::X</c> and <c>Feedback::X</c> come from the name table). Conversions only; the
    /// facade guards every call. A null color is passed on as the native "unset".
    /// </summary>
    internal sealed class AndroidAppearance : INativeAppearance
    {
        public bool SetColor(string key, int? argb)
        {
            var appearance = NativeBugsee.Appearance;
            appearance.SetColor(key, argb.HasValue ? Java.Lang.Integer.ValueOf(argb.Value) : null);
            return true;
        }

        public int? GetColor(string key) => NativeBugsee.Appearance.GetColor(key)?.IntValue();

        public bool SetString(string key, string? value)
        {
            NativeBugsee.Appearance.SetString(key, value);
            return true;
        }

        public string? GetString(string key) => NativeBugsee.Appearance.GetString(key);
    }
}
