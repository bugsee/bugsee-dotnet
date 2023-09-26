using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace BugseePlugin.Internals
{
    internal static class BugseeVersions
    {
        static BugseeVersions() { }

        public static string BugseePluginVersion { get => "1.0.1"; }
        public static string BugseePluginBuild { get => "7b88f0b"; }
        public static string BugseeIosVersion { get => "4.0.0"; }
        public static string BugseeAndroidVersion { get => "4.0.0"; }
    }
}
