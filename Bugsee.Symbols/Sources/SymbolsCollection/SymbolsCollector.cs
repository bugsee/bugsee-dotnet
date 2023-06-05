using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Text.RegularExpressions;

namespace BugseePlugin.Symbols.SymbolsCollection
{
    /*
     * IMPORTANT:
     * 
     * When collecting symbols for .NET/Xamarin, we need to make
     * sure we pick the right files. When build completes, we may
     * end up having multiple files with the same name both in
     * target path root and mSYM folders. Files in mSYM folder have
     * higher priority here over the ones in the root. Previously,
     * we've picked them all irrespectively and that led to the
     * invalid symbolication results.
     * 
     * We also may have multiple entries in mSYM folder for each
     * of the assembly. This is expected and is made for each of
     * the target ABIs selected in the project options.
    */

    /**
     * When AOT enabled, build produces two types of debug
     * information:
     * 1. Managed debug data stored in PDB/MDB
     * 2. Native debug data stored in MSYM
     * 
     * #1 is easy to read, as it's either stored as a
     * dedicated file with the same name and replaced
     * extension. Also, debug information can be
     * embdedded, in which case there will no be any
     * separate file and all the data will be included
     * into the target binary.
     * 
     * #2 contains offsets maps, which let us pick native offset
     * (i.e. memory location) and map it to the IL offset, and
     * hence get the line number and file name info.
     */

    internal sealed class SymbolsCollector
    {
        private static readonly string[] AOT_ARCHITECTURES = new string[] {
            "64",
            "32"
        };

        private static string[] reservedBugseeAssemblies = new string[] {
            "Bugsee.dll",
            "Bugsee.dll.msym",
            "Bugsee.iOSBindings.dll",
            "Bugsee.iOSBindings.dll.msym",
            "Bugsee.AndroidBindings.dll",
            "Bugsee.AndroidBindings.dll.msym"
        };
        private static Regex symbolFileRegex = new Regex("((\\.mdb)|(\\.pdb))$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static Regex aotIdRegex = new Regex("[a-f0-9]{32}", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        [Serializable]
        [DataContract]
        private sealed class SymbolsManifestItem
        {
            [DataMember]
            public string[] uuids;
            [DataMember]
            public string name = "";
            [DataMember]
            public string entry = "";
            [DataMember]
            public string platform = "";
            [DataMember]
            public string arch = "";
            [DataMember]
            public string version = "";
            [DataMember]
            public string build = "";
            [DataMember]
            public string format = "";
        }

        [Serializable]
        [DataContract]
        private sealed class SymbolsManifest
        {
            [DataMember]
            public SymbolsManifestItem[] items;
            [DataMember]
            public string created = "";
            [DataMember]
            public string uuid = "";
        }

        private sealed class SymbolsCollectionContext
        {
            internal SymbolsCollectionContext(Context context)
            {
                Architectures = new List<SymbolsCollectionContextArch>();
                MsymData = new MsymData();
                Context = context;
            }

            public Context Context { get; private set; }

            public MsymData MsymData { get; private set; }

            public List<SymbolsCollectionContextArch> Architectures { get; private set; }

            public SymbolsCollectionContextArch GetArchForAotId(string aotId)
            {
                return Architectures.FirstOrDefault(arch => arch.AotIds.Any(a => a == aotId));
            }
        }

        private sealed class MsymData
        {
            internal MsymData()
            {
                Assemblies = new List<string>();
                Msyms = new List<string>();
            }

            public List<string> Assemblies { get; private set; }
            public List<string> Msyms { get; private set; }
        }

        private sealed class SymbolsCollectionContextArch
        {
            internal SymbolsCollectionContextArch()
            {
                AotIds = new List<string>();
            }

            public string EntryAssemblyAotId { get; set; }
            public List<string> AotIds { get; private set; }
        }



        public static IEnumerable<SymbolEntry> CollectSymbolicationAssemblies(Context context)
        {
            if (string.IsNullOrEmpty(context.TargetFileOutputDir))
            {
                return new List<SymbolEntry>();
            }

            var symbolsContext = new SymbolsCollectionContext(context);

            FillContextWithAotData(symbolsContext);
            FillMsymData(symbolsContext);

            // Collect data in MSYM folder first, and then additionally collect it
            // in the target build folder
            return CollectAssembliesAfterMsym(symbolsContext, CollectAssembliesFromMsym(symbolsContext));
        }

        public static bool AddDsymToZip(string zipFilePath, string path)
        {
            if (!string.IsNullOrEmpty(path) && Directory.Exists(path))
            {
                // Remember that .dSYM is actually a directory
                ZipFile.CreateFromDirectory(path, zipFilePath, CompressionLevel.Optimal, true);

                return true;
            }

            return false;
        }

        public static bool AddSymbolsToZip(string zipFilePath, IEnumerable<SymbolEntry> files)
        {
            if (!string.IsNullOrEmpty(zipFilePath) && File.Exists(zipFilePath))
            {
                using (var zip = ZipFile.Open(zipFilePath, ZipArchiveMode.Update))
                {
                    foreach (var file in files)
                    {
                        zip.CreateEntryFromFile(file.FullPath, $"{file.GetUUID()}.bmf");
                    }

                    try
                    {
                        var manifestStream = zip.CreateEntry("manifest.json").Open();
                        PutEntriesManifestIntoStream(files, manifestStream);
                        manifestStream.Close();
                    }
                    catch (Exception e)
                    {
                        Runtime.Log("Failed to put manifest into symbols bundle. Original error:\n" + e.ToString());
                    }

                    return true;
                }
            }

            return false;
        }

        private static void FillContextWithAotData(SymbolsCollectionContext context)
        {
            var mtouchCacheDir = Path.Combine(context.Context.GetIntermediateOutputDirWithSymbols(), "mtouch-cache");
            if (!Directory.Exists(mtouchCacheDir))
            {
                return;
            }

            var targetAsmName = Path.GetFileName(context.Context.TargetFile) + ".msym";

            void FillArchitecturesAndAotId(string absoluteAotDataDirPath)
            {
                var targetMsymAssembly = Directory.GetFiles(absoluteAotDataDirPath, targetAsmName, SearchOption.AllDirectories)
                    .Where(dir => aotIdRegex.IsMatch(dir))
                    .FirstOrDefault();

                if (!string.IsNullOrEmpty(targetMsymAssembly))
                {
                    var contextArch = new SymbolsCollectionContextArch
                    {
                        EntryAssemblyAotId = Directory.GetParent(targetMsymAssembly).Name
                    };

                    var aotIds = Directory.GetDirectories(absoluteAotDataDirPath)
                        .Select(dir => Path.GetFileName(dir))
                        .Where(name => aotIdRegex.IsMatch(name))
                        .ToList();

                    contextArch.AotIds.AddRange(aotIds);

                    context.Architectures.Add(contextArch);
                }
            }

            // In device-specific build, there is only one architecture
            if (context.Context.IsDeviceSpecificBuild)
            {
                var absoluteAotDataDirPath = Path.Combine(mtouchCacheDir, "3-Build", "Msym");
                if (Directory.Exists(absoluteAotDataDirPath))
                {
                    FillArchitecturesAndAotId(absoluteAotDataDirPath);
                }
            }
            else
            {
                foreach (var arch in AOT_ARCHITECTURES)
                {
                    var absoluteAotDataDirPath = Path.Combine(mtouchCacheDir, arch, "3-Build", "Msym");
                    if (!Directory.Exists(absoluteAotDataDirPath))
                    {
                        continue;
                    }

                    FillArchitecturesAndAotId(absoluteAotDataDirPath);
                }
            }
        }

        private static void PutEntriesManifestIntoStream(IEnumerable<SymbolEntry> entries, Stream stream)
        {
            var manifest = new SymbolsManifest();

            // date and time in ISO
            manifest.uuid = Guid.NewGuid().ToString("N"); // for now this is random
            manifest.created = DateTime.Now.ToString("o");
            manifest.items = entries.Select(entry =>
            {
                return new SymbolsManifestItem
                {
                    name = entry.Name,
                    uuids = entry.GetUUIDs(),
                    entry = $"{entry.GetUUID()}.{entry.DebugSymbolFormat}",
                    build = entry.Build ?? "",
                    version = entry.Version ?? "",
                    format = entry.DebugSymbolFormat ?? "",

                    // TODO: fill fields below
                    arch = "",
                    platform = ""
                };
            }).ToArray();

            var serialializer = new System.Runtime.Serialization.Json.DataContractJsonSerializer(typeof(SymbolsManifest));
            serialializer.WriteObject(stream, manifest);
            serialializer = null;
        }

        private static void FillMsymData(SymbolsCollectionContext context)
        {
            var msymDirectories = Directory.EnumerateDirectories(
                context.Context.GetOutputDirWithSymbols(),
                "*.mSYM",
                SearchOption.TopDirectoryOnly
            );

            var msymDirectory = msymDirectories.FirstOrDefault();
            if (!string.IsNullOrEmpty(msymDirectory))
            {
                var allFiles = Directory.EnumerateFiles(msymDirectory, "*", SearchOption.AllDirectories);

                // we pick ahead all the ".msym" files to prevent future
                // requests for each of the assembly
                var msymFiles = allFiles.Where(file => file.EndsWith(".msym", StringComparison.InvariantCultureIgnoreCase));
                var assemblyFiles = allFiles.Where(file => IsSymbolicationAssembly(file));

                context.MsymData.Msyms.AddRange(msymFiles);
                context.MsymData.Assemblies.AddRange(assemblyFiles);
            }
        }

        private static IEnumerable<SymbolEntry> CollectAssembliesFromMsym(SymbolsCollectionContext context)
        {
            if (context.MsymData.Assemblies.Count > 0)
            {
                return context.MsymData.Assemblies
                    .Select(assemblyPath => CreateSymbolEntries(new FileInfo(assemblyPath), context))
                    .SelectMany(entry => entry);
            }

            return new List<SymbolEntry>();
        }

        private static IEnumerable<SymbolEntry> CollectAssembliesAfterMsym(SymbolsCollectionContext context, IEnumerable<SymbolEntry> collectedEntries)
        {
            var result = new List<SymbolEntry>(collectedEntries);

            var allFiles = Directory.EnumerateFiles(context.Context.TargetFileOutputDir, "*", SearchOption.TopDirectoryOnly);
            var topEntries = allFiles.Where(file => IsSymbolicationAssembly(file))
                .Select(file => CreateSymbolEntries(new FileInfo(file), context))
                .ToList();

            foreach (IEnumerable<SymbolEntry> topEntrySet in topEntries)
            {
                var topEntry = topEntrySet.FirstOrDefault();
                if (topEntry != null)
                {
                    if (result.Any(cEntry => string.Compare(cEntry.Mvid, topEntry.Mvid, true) == 0))
                    {
                        continue;
                    }

                    result.AddRange(topEntrySet);
                }
            }

            return result;
        }


        public static IEnumerable<string> GetNativeSymbolFolders(Context context)
        {
            var dirWithSymbols = context.GetOutputDirWithSymbols();

            if (string.IsNullOrEmpty(dirWithSymbols))
            {
                return new string[] { };
            }

            return GetNativeSymbolsFolderPaths(dirWithSymbols);
        }

        private static SymbolEntry CreateSymbolEntry(FileInfo assemblyFile, string msymPath, SymbolsCollectionContext context)
        {
            var id = assemblyFile.Directory.Name;
            var fileName = assemblyFile.Name;
            var filePath = assemblyFile.FullName;
            var symbolPath = GetSymbolsForAssembly(assemblyFile.FullName);

            var entry = new SymbolEntry()
            {
                Mvid = id,
                Name = fileName,
                AssemblyPath = filePath,
                DebugSymbolsPath = symbolPath,
                MsymPath = msymPath,
                LastUpdate = assemblyFile.LastWriteTime,
                DebugSymbolFormat = context.Context.TargetDebugSymbolFormat
            };

            if (!string.IsNullOrEmpty(msymPath))
            {
                var msymDirectory = Directory.GetParent(msymPath);
                if (msymDirectory != null)
                {
                    entry.AotId = msymDirectory.Name;

                    var arch = context.GetArchForAotId(entry.AotId);
                    if (arch != null)
                    {
                        entry.EntryAssemblyAotId = arch.EntryAssemblyAotId;
                    }
                }
            }

            var assemblyData = Runtime.ReadAssemblyData(filePath, false);
            if (!string.IsNullOrEmpty(assemblyData.Uuid))
            {
                Runtime.Log($"Picking assembly for symbols extraction: [{entry.AssemblyPath} <{assemblyData.Uuid}>]");

                entry.Mvid = assemblyData.Uuid;
                entry.Version = assemblyData.Version;
                entry.Build = assemblyData.Build;
            }
            else
            {
                Runtime.Log($"Failed to extract data from {filePath}. Some data may not be available.");
            }

            return entry;
        }

        private static IEnumerable<SymbolEntry> CreateSymbolEntries(FileInfo assemblyFile, SymbolsCollectionContext context)
        {
            List<SymbolEntry> result = new List<SymbolEntry>();
            IEnumerable<string> msymPaths = null;

            // there can be several ".msym" files per single assembly
            if (context.MsymData.Msyms.Any())
            {
                // for iOS we need ".msym" files because they contain native
                // offsets for the selected architectures (e.g. ARMv7, ARM64)
                msymPaths = GetMsymsForAssembly(assemblyFile, context);

                if (msymPaths.Any())
                {
                    result.AddRange(msymPaths.Select(msymPath => CreateSymbolEntry(assemblyFile, msymPath, context)));
                }
            }

            // this one will be added as a non-AOT. For Android this is the
            // default, whereas for iOS this one is used as fallback
            result.Add(CreateSymbolEntry(assemblyFile, null, context));

            return result;
        }

        private static bool IsTargetDir(string dirName, bool isManaged)
        {
            var loweredDirName = dirName.ToLowerInvariant();

            if (isManaged)
            {
                if (loweredDirName.EndsWith("apk.msym", StringComparison.OrdinalIgnoreCase))
                {
                    // Android case
                    return true;
                }

                if (loweredDirName.EndsWith("app.msym", StringComparison.OrdinalIgnoreCase))
                {
                    // iOS case
                    return true;
                }
            }
            else
            {
                // iOS case only (for now)
                return loweredDirName.EndsWith(".dsym", StringComparison.OrdinalIgnoreCase);
            }

            return false;
        }

        private static IEnumerable<string> GetNativeSymbolsFolderPaths(string parentFolderPath)
        {
            return Directory.EnumerateDirectories(parentFolderPath, "*", SearchOption.AllDirectories)
                            .Where(dirName => IsTargetDir(dirName, false));
        }

        private static bool IsBugseeAssembly(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return false;
            }

            return reservedBugseeAssemblies.Any((arg) => path.EndsWith(arg, StringComparison.OrdinalIgnoreCase));
        }

        private static bool IsSymbolFile(string fileName)
        {
            if (string.IsNullOrEmpty(fileName))
            {
                return false;
            }

            return Options.SymbolFilesExtensions.Contains(Path.GetExtension(fileName));
        }

        private static bool IsAssembly(string fileName)
        {
            if (string.IsNullOrEmpty(fileName))
            {
                return false;
            }

            return Options.AssemblyFilesExtensions.Any((arg) => fileName.EndsWith(arg, StringComparison.OrdinalIgnoreCase));
        }

        private static bool IsSystemAssembly(string fileName)
        {
            if (string.IsNullOrEmpty(fileName))
            {
                return false;
            }

            if (!fileName.EndsWith("dll", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            AssemblyName an = null;

            try
            {
                an = AssemblyName.GetAssemblyName(fileName);
            }
            catch { }

            if (an == null)
            {
                return false;
            }

            var keyToken = an.GetPublicKeyToken();

            if (keyToken == null)
            {
                return false;
            }

            return Utils.IsSystemPublicKeyToken(keyToken);
        }

        private static bool AreSymbolsPresent(string fileName)
        {
            var dir = Path.GetDirectoryName(fileName);
            var onlyName = Path.GetFileNameWithoutExtension(fileName);
            var onlyExt = Path.GetExtension(fileName);
            var sampleDir = Path.Combine(dir, onlyName);

            // MDB appends ".mdb" extension to original file name
            // PDB replaces original extension with ".pdb"

            return File.Exists(sampleDir + onlyExt + ".mdb") || File.Exists(sampleDir + ".pdb") ||
                       File.Exists(sampleDir + ".mdb") || File.Exists(sampleDir + onlyExt + ".pdb");
        }

        private static bool IsSymbolicationAssembly(string fileName)
        {
            return IsAssembly(fileName) &&
                !IsSystemAssembly(fileName) &&
                !IsBugseeAssembly(fileName);

            // Symbols can be embedded
            // AreSymbolsPresent(fileName);
        }

        private static string GetSymbolsForAssembly(string assemblyPath)
        {
            var pdbPath = Path.ChangeExtension(assemblyPath, ".pdb");
            if (File.Exists(pdbPath))
            {
                return pdbPath;
            }

            var mdbPath = $"{assemblyPath}.mdb";
            if (File.Exists(mdbPath))
            {
                return mdbPath;
            }

            return null;
        }

        private static IEnumerable<string> GetMsymsForAssembly(FileInfo assemblyFile, SymbolsCollectionContext context)
        {
            var assemblyName = assemblyFile.Name;
            var msymName = $"{assemblyName}.msym";

            return from msymEntry in context.MsymData.Msyms
                   where !string.IsNullOrEmpty(msymEntry) && msymEntry.EndsWith(msymName, StringComparison.InvariantCultureIgnoreCase)
                   select msymEntry;
        }
    }
}
