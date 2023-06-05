using System;
using System.IO;
using System.Collections.Generic;

namespace BugseePlugin.Symbols.Sources.Cache
{
    internal static class SymbolsCache
    {
        private static string cacheDir = "";
        private static string cacheFile = "";
        private static HashSet<string> modules = new HashSet<string>();


        static SymbolsCache()
        {
            Init();
        }

        /// <summary>
        /// Adds specified identifier to cache
        /// </summary>
        /// <param name="mvid">Mvid.</param>
        public static void AddModule(string mvid)
        {
            modules.Add(mvid);

            Save();
        }

        /// <summary>
        /// Adds multiple identifiers to cache
        /// </summary>
        /// <param name="mvids">Mvids.</param>
        public static void AddModules(IEnumerable<string> mvids)
        {
            foreach (var mvid in mvids)
            {
                if (!string.IsNullOrEmpty(mvid))
                {
                    modules.Add(mvid);
                }
            }

            Save();
        }

        /// <summary>
        /// Checks whether specified identifier is already cached
        /// </summary>
        /// <returns><c>true</c>, if module was hased, <c>false</c> otherwise.</returns>
        /// <param name="mvid">Mvid.</param>
        public static bool HasModule(string mvid)
        {
            if (string.IsNullOrEmpty(mvid))
            {
                return false;
            }

            return modules.Contains(mvid);
        }

        private static void Init()
        {
            var appDir = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.Create);
            var bugseeCacheDir = Path.Combine(appDir, "Bugsee/Cache");
            var bugseeCacheFile = Path.Combine(bugseeCacheDir, "uploaded-sym.lst");

            if (!Directory.Exists(bugseeCacheDir))
            {
                try
                {
                    Directory.CreateDirectory(bugseeCacheDir);
                }
                catch { }
            }

            if (!File.Exists(bugseeCacheFile))
            {
                try
                {
                    File.WriteAllBytes(bugseeCacheFile, new byte[] { });
                }
                catch { }
            }

            cacheDir = bugseeCacheDir;
            cacheFile = bugseeCacheFile;

            Load();
        }

        private static void Load()
        {
            try
            {
                var lines = File.ReadAllLines(cacheFile, System.Text.Encoding.UTF8);

                modules = new HashSet<string>(lines);
            }
            catch { }
        }

        private static void Save()
        {
            try
            {
                File.WriteAllLines(cacheFile, modules, System.Text.Encoding.UTF8);
            }
            catch { }
        }
    }
}
