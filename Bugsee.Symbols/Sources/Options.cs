using System;


namespace BugseePlugin.Symbols
{
    internal sealed class Options
    {
        private static readonly string[] assemblyExtesions = new string[] {
            ".exe",
            ".dll"
        };

        private static string[] symbolFileExtensions = new string[] {
            ".mdb",
            ".msym",
            ".pdb"
        };

        private static string apiEndpoint = "https://api.bugsee.com/v2";


        public static string DefaultApiOrigin { get => apiEndpoint; internal set => apiEndpoint = value; }
        public static string[] SymbolFilesExtensions { get => symbolFileExtensions; }
        public static string[] AssemblyFilesExtensions { get => assemblyExtesions; }
        public static int SymbolFilePeriod { get => 3600; }
    }
}
