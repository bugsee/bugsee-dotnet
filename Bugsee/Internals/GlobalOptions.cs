using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading;

namespace BugseePlugin.Internals
{
    internal static class BugseeGlobalOptions
    {
        static BugseeGlobalOptions()
        {
            // Set defaults
            IsNetworkEnabled = true;
            IsWebSocketEnabled = true;
            IsNetworkReadAheadEnabled = false;
            MaxNetworkBodySize = Utils.MAX_BODY_LENGTH;
        }

        public static bool IsNetworkEnabled { get; set; }
        public static bool IsWebSocketEnabled { get; set; }
        public static bool IsNetworkReadAheadEnabled { get; set; }

        private static volatile int maxNetworkBodySize;
        public static int MaxNetworkBodySize
        {
            get => maxNetworkBodySize;
            set => maxNetworkBodySize = value;
        }
    }
}
