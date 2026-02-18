using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace BugseePlugin.Internals
{
    internal static class BugseeVersions
    {
        static BugseeVersions() { }

        public static string BugseePluginVersion { get => "5.8.10"; }
        public static string BugseePluginBuild { get => "8d1c065"; }
        public static string BugseeIosVersion { get => "5.5.9"; }
        public static string BugseeAndroidVersion { get => "5.9.4"; }
    }
}
