using System;
using System.Collections.Generic;
using System.IO;
using BugseePlugin.Symbols.FileSystem;
using BugseePlugin.Symbols.SymbolsCollection;
using System.Linq;
using BugseePlugin.Symbols.Sources.Cache;
using BugseePlugin.Symbols.Networking;

namespace BugseePlugin.Symbols
{
    public class Runner
    {
        public bool Execute(Context context)
        {
            Runtime.LoadCecilAssemblies();

            Runtime.SetAssemblyResolver(CustomResolver.CreateResolver(context));

            Log($"Received target file '{context.TargetFile}'.");

            context.TargetAssemblyData = Runtime.ReadAssemblyData(context.TargetFile);

            if (context.TargetAssemblyData.CustomData != null)
            {
                if (context.TargetAssemblyData.CustomData.ContainsKey("endpoint"))
                {
                    // Override endpoint if such option present
                    Options.DefaultApiOrigin = context.TargetAssemblyData.CustomData["endpoint"];
                }

                if (context.TargetAssemblyData.CustomData.ContainsKey("format"))
                {
                    // Override symbol format if such option present
                    context.TargetDebugSymbolFormat = context.TargetAssemblyData.CustomData["format"];
                }
            }

            if (!string.IsNullOrEmpty(context.TargetAssemblyData.BugseeApplicationToken))
            {
                // TODO(krassx): Make operations below parallel again
                // This is synchronous for now, but make it parallel again. We've
                // got into a case when parallel requests were deadlocked due to
                // some internal synchronization kicked in, so we need to revisit
                // it some time later
                ProcessMsym(context);
                ProcessDsym(context);
            }
            else
            {
                Log("No application token found. Ensure you set it via BugseeAppToken attribute for target assembly.");
            }

            Log("Symbol collection completed.");

            return true;
        }


        /// <summary>
        /// Collects and uploads managed debug symbols (.mSYM)
        /// </summary>
        private void ProcessMsym(Context context)
        {
            Log($"Starting collecting managed symbols for [{context.TargetFile}]");

            var debugSymbolsFormatProvider = Formats.DebugSymbolsFormatProviderFactory.GetFormatProvider(context.TargetDebugSymbolFormat);

            IEnumerable<SymbolEntry> symbolsEntries = null;

            using (var tempFile = new FileKeeper(Path.GetTempFileName(), false, true))
            {
                try
                {
                    var symbolicationAssemblies = SymbolsCollector.CollectSymbolicationAssemblies(context);

                    if (symbolicationAssemblies?.Any() ?? false)
                    {
                        // we call ToList() excplicitly here to eagerly
                        // fill the resulting IEnumerable.

                        // NOTE: symbol cache check below is absent for now
                        // as we need to bypass it when project is built and
                        // then archieved for publishing. In this case,
                        // final assembly is transformed (or rebuilt) with
                        // thr same MVID and placed into mSYM folder.
                        // With this cache in place, we will not be able to
                        // forcefully push the BSF to our servers and hence
                        // symbolication will be invalid.
                        symbolsEntries = Transform.TransformAssemblies(symbolicationAssemblies, debugSymbolsFormatProvider).ToList();

                        if (symbolsEntries?.Any() ?? false)
                        {
                            Log($"Took {symbolsEntries.Count()} assemblies for extraction");

                            if (SymbolsCollector.AddSymbolsToZip(tempFile.FilePath, symbolsEntries))
                            {
                                Log($"Symbols bundle ready. Uploading...");

                                var assemblyParamsCopy = context.TargetAssemblyData.ToDictionary();

                                assemblyParamsCopy.Add("overwrite", true);

                                var requestBody = Newtonsoft.Json.JsonConvert.SerializeObject(assemblyParamsCopy);

                                if (HttpApi.UploadSymbols(context.TargetAssemblyData.BugseeApplicationToken, tempFile.FilePath, requestBody))
                                {
                                    Log($"Managed symbols uploaded");

                                    SymbolsCache.AddModules(from entry in symbolsEntries select entry.Mvid);
                                }
                                else
                                {
                                    Log($"Managed symbols upload failed");
                                }
                            }
                            else
                            {
                                Log($"Managed symbols bundling failed");
                            }
                        }
                        else
                        {
                            Log("Found no valid managed assemblies for symbols extraction");
                        }
                    }
                    else
                    {
                        Log("No assemblies found to extract symbols from");
                    }
                }
                catch (Exception ex)
                {
                    Log($"{ex.Message}\n{ex.StackTrace}");
                }
                finally
                {
                    Utils.DeleteFiles(symbolsEntries.Select(a => a.FullPath));
                }
            }
        }

        /// <summary>
        /// Collects and uploads native debug symbols (.dSYM)
        /// </summary>
        private void ProcessDsym(Context context)
        {
            Log($"Starting collecting native symbols for [{context.TargetFile}]");

            try
            {
                var nativeSymbolFolders = SymbolsCollector.GetNativeSymbolFolders(context);
                if (nativeSymbolFolders.Any())
                {
                    // Eagerly fetch all IEnumerable results
                    var nativeFoldersList = nativeSymbolFolders.ToList();

                    foreach (var symbolFolder in nativeFoldersList)
                    {
                        using (var tempFile = new FileKeeper(Path.GetTempFileName(), true, true))
                        {
                            // TODO: Add symbols cache check
                            var symbolName = Path.GetFileName(symbolFolder);

                            Log($"Found native symbols package [{symbolName}]. Bundling...");

                            if (SymbolsCollector.AddDsymToZip(tempFile.FilePath, symbolFolder))
                            {
                                Log($"Native symbols package [{symbolName}] was successfully bundled. Uploading...");

                                var assemblyParams = context.TargetAssemblyData
                                    .ToDictionary()
                                    .Where(entry => entry.Key != "uuid")
                                    .ToDictionary(entry => entry.Key, entry => entry.Value);

                                var requestBody = Newtonsoft.Json.JsonConvert.SerializeObject(assemblyParams);

                                if (HttpApi.UploadSymbols(context.TargetAssemblyData.BugseeApplicationToken, tempFile.FilePath, requestBody))
                                {
                                    Log($"Symbols package [{symbolName}] was successfully uploaded.");
                                }
                                else
                                {
                                    Log($"Native symbols upload failed");
                                }
                            }
                            else
                            {
                                Log($"Native symbols bundling failed");
                            }
                        }
                    }

                    Log($"Native symbols uploaded");
                }
                else
                {
                    Log("No native symbols found to upload");
                }
            }
            catch (Exception ex)
            {
                Log($"{ex.Message}\n{ex.StackTrace}");
            }
        }

        private void Log(string message, bool isWarning = false)
        {
            if (isWarning)
            {
                Runtime.LogWarning(message);
            }
            else
            {
                Runtime.Log(message);
            }
        }
    }
}
