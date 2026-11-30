using System;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Safety;

namespace BugseePlugin.Internal.Facade.Appearance
{
    /// <summary>
    /// The one place appearance values are read and written (design rule 3: never throws). The native key comes from the
    /// <see cref="AppearanceTable"/>; a name the running platform lacks is ignored when written (one debug warning per name and
    /// platform, naming the property, never the value) and reads as null, instead of throwing (the plan's decision on WB 14.3).
    /// </summary>
    internal static class AppearanceAccess
    {
        public static BugseeColor? GetColor(AppearanceArea area, string name) =>
            Guard.Run<BugseeColor?>(() =>
            {
                var key = KeyOf(area, name, AppearanceValueKind.Color, out var runtime);
                if (key == null)
                {
                    return null;
                }
                var argb = runtime.Appearance.GetColor(key);
                return argb.HasValue ? BugseeColor.FromArgb(argb.Value) : (BugseeColor?)null;
            }, null, Label(area, name));

        public static void SetColor(AppearanceArea area, string name, BugseeColor? value) =>
            Guard.Run(() =>
            {
                var key = KeyForWrite(area, name, AppearanceValueKind.Color, out var runtime);
                if (key != null)
                {
                    runtime.Appearance.SetColor(key, value?.ToArgb());
                }
            }, Label(area, name));

        public static string? GetString(AppearanceArea area, string name) =>
            Guard.Run<string?>(() =>
            {
                var key = KeyOf(area, name, AppearanceValueKind.Text, out var runtime);
                return key == null ? null : runtime.Appearance.GetString(key);
            }, null, Label(area, name));

        public static void SetString(AppearanceArea area, string name, string? value) =>
            Guard.Run(() =>
            {
                var key = KeyForWrite(area, name, AppearanceValueKind.Text, out var runtime);
                if (key != null)
                {
                    runtime.Appearance.SetString(key, value);
                }
            }, Label(area, name));

        private static string Label(AppearanceArea area, string name) => "Appearance." + area + "." + name;

        /// <summary>The native key for a read, or null (no table entry, wrong kind, or the platform lacks the name).</summary>
        private static string? KeyOf(AppearanceArea area, string name, AppearanceValueKind kind, out FacadeRuntime runtime)
        {
            runtime = FacadeRuntime.Current;
            var entry = AppearanceTable.Find(area, name);
            return entry == null || entry.Kind != kind ? null : entry.KeyFor(runtime.Platform);
        }

        /// <summary>The native key for a write; null after telling the developer why nothing was written.</summary>
        private static string? KeyForWrite(AppearanceArea area, string name, AppearanceValueKind kind, out FacadeRuntime runtime)
        {
            runtime = FacadeRuntime.Current;
            var entry = AppearanceTable.Find(area, name);
            if (entry == null || entry.Kind != kind)
            {
                return null;
            }
            var platform = runtime.Platform;
            if (platform == null)
            {
                runtime.NoteDropped(Label(area, name));
                return null;
            }
            var key = entry.KeyFor(platform);
            if (key == null)
            {
                var where = platform == NativePlatform.Android ? "Android" : "iOS";
                FacadeDiagnostics.WarnOnce(
                    "appearance:" + area + "." + name + ":" + where,
                    Label(area, name) + " is not available on " + where + " (the SDK has no such setting there); the value was ignored.");
            }
            return key;
        }
    }
}
