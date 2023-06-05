using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BugseePlugin.Symbols.SymbolsCollection;
using BugseePlugin.Symbols.Formats;

namespace BugseePlugin.Symbols
{
    internal sealed class Transform
    {
        public static IEnumerable<SymbolEntry> TransformAssemblies(IEnumerable<SymbolEntry> symbolEntries, IDebugSymbolsFormatProvider debugFormatProvider)
        {
            return symbolEntries.Select(entry => TransformAssembly(entry, debugFormatProvider))
                                .Where(entry => !string.IsNullOrEmpty(entry.FullPath));
        }

        private static SymbolEntry TransformAssembly(SymbolEntry entry, IDebugSymbolsFormatProvider debugFormatProvider)
        {
            var targetFile = Path.GetTempFileName();
            var symParser = debugFormatProvider.CreateParser(entry);
            var fileWriter = debugFormatProvider.CreateWriter();

            void UnsetTargetFile()
            {
                try
                {
                    File.Delete(targetFile);
                }
                finally
                {
                    targetFile = null;
                }
            }

            try
            {
                var symbolDataEntry = symParser.ParseSymbols();
                if (symbolDataEntry != null)
                {
                    fileWriter.Write(targetFile, symbolDataEntry);
                    Runtime.Log($"Symbol file transformed [{entry.AssemblyPath} <{entry.GetUUID()}>]");
                }
                else
                {
                    UnsetTargetFile();
                }
            }
            catch (Exception ex)
            {
                Runtime.Log($"Failed to transform symbol file [{entry.AssemblyPath} <{entry.GetUUID()}>]: {ex.Message}\n{ex.StackTrace}");

                UnsetTargetFile();
            }

            entry.FullPath = targetFile;

            return entry;
        }
    }
}
