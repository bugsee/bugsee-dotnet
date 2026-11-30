using System.Runtime.CompilerServices;

namespace BugseePlugin.Internal.Facade.Appearance
{
    /// <summary>The one place appearance values are read and written (stub: nothing yet).</summary>
    internal static class AppearanceAccess
    {
        public static BugseeColor? GetColor(AppearanceArea area, string name, [CallerMemberName] string member = "") => null;

        public static void SetColor(AppearanceArea area, string name, BugseeColor? value, [CallerMemberName] string member = "")
        {
        }

        public static string? GetString(AppearanceArea area, string name, [CallerMemberName] string member = "") => null;

        public static void SetString(AppearanceArea area, string name, string? value, [CallerMemberName] string member = "")
        {
        }
    }
}
