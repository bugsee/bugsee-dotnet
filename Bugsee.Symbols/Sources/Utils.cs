using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace BugseePlugin.Symbols
{
    internal sealed class Utils
    {
        private static readonly string[] frameworkPublicKeys = new string[] {
            "b77a5c561934e089",
            "31bf3856ad364e35",
            "b03f5f7f11d50a3a",
            "89845dcd8080cc91",
            "84e04ff9cfb79065",
            "7cec85d7bea7798e",
            "0738eb9f132ed756"

            // TODO: Add more system PublicKeyToken(s)
        };

        internal static bool IsSystemPublicKeyToken(byte[] pk)
        {
            if (pk != null && pk.Length > 0)
            {
                return frameworkPublicKeys.Contains(String.Concat(pk.Select(i => i.ToString("x2"))));
            }

            return false;
        }

        internal static void DeleteFiles(IEnumerable<string> files)
        {
            foreach (var file in files)
            {
                try
                {
                    if (!string.IsNullOrEmpty(file) && File.Exists(file))
                    {
                        File.Delete(file);
                    }
                }
                catch { }
            }
        }
    }
}
