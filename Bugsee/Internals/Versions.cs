using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace BugseePlugin.Internals
{
    internal static class BugseeVersions
    {
        static BugseeVersions() { }

        public static string BugseePluginVersion { get => "1.0.0-beta.1"; }
        public static string BugseePluginBuild { get => "edd0303"; }
        public static string BugseeIosVersion { get => "3.6.1"; }
        public static string BugseeAndroidVersion { get => "3.8.1"; }
    }
}
