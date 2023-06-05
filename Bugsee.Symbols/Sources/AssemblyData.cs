using System;
using System.Collections.Generic;

namespace BugseePlugin.Symbols
{
    public sealed class AssemblyData
    {
        internal AssemblyData()
        {
        }

        public string BugseeApplicationToken { get; set; }
        public string Uuid { get; set; }
        public string Version { get; set; }
        public string Build { get; set; }

        public IDictionary<string, string> CustomData { get; set; }

        public IDictionary<string, object> ToDictionary()
        {
            return new Dictionary<string, object>() {
                { "appToken", BugseeApplicationToken },
                { "uuid", Uuid },
                { "version", Version },
                { "build", Build }
            };
        }
    }
}
