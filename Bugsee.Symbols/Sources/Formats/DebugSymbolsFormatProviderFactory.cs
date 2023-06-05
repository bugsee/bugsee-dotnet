using System;
using System.Collections.Generic;
using BugseePlugin.Symbols.Formats.Parsers;

namespace BugseePlugin.Symbols.Formats
{
    internal sealed class DebugSymbolsFormatProviderFactory
    {
        private static IDictionary<string, IDebugSymbolsFormatProvider> providersInstances = new Dictionary<string, IDebugSymbolsFormatProvider>();

        public DebugSymbolsFormatProviderFactory()
        {
        }

        private static IDebugSymbolsFormatProvider GetBMFFormatProvider()
        {
            if (!providersInstances.ContainsKey("bmf"))
            {
                providersInstances.Add("bmf", new Mapping.MappingDebugFormatProvider());
            }

            return providersInstances["bmf"];
        }

        private static IDebugSymbolsFormatProvider GetBSFFormatProvider()
        {
            if (!providersInstances.ContainsKey("bsf"))
            {
                providersInstances.Add("bsf", new Bsf.BsfDebugFormatProvider());
            }

            return providersInstances["bsf"];
        }

        internal static IDebugSymbolsFormatProvider GetFormatProvider(string formatName)
        {
            switch (formatName)
            {
                case "bmf":
                    return GetBMFFormatProvider();

                case "bsf":
                    return GetBSFFormatProvider();

                default:
                    break;
            }

            return null;
        }
    }
}
