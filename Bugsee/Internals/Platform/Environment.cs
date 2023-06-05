using System;
using System.Text.RegularExpressions;

namespace BugseePlugin.Internals.Platform
{
	internal sealed class PlatformEnvironment
    {
        internal PlatformEnvironment()
		{
		}

        public static RuntimeInfo CurrentRuntime { get; } = RuntimeParser.GetRuntime();
    }
}

