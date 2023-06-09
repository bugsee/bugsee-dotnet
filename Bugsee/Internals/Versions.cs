using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace BugseePlugin.Internals
{
    internal static class BugseeVersions
    {
        static BugseeVersions() { }

        public static string BugseePluginVersion { get => "BUGSEE_PLUGIN_VERSION"; }
        public static string BugseePluginBuild { get => "BUGSEE_PLUGIN_BUILD"; }
        public static string BugseeIosVersion { get => "BUGSEE_IOS_VERSION"; }
        public static string BugseeAndroidVersion { get => "BUGSEE_ANDROID_VERSION"; }
    }
}
