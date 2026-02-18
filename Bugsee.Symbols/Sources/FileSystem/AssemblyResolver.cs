using System;
using System.IO;
using System.Linq;
using Mono.Cecil;

namespace BugseePlugin.Symbols.FileSystem
{
    internal class CustomResolver : BaseAssemblyResolver
    {
        private DefaultAssemblyResolver defaultResolver;

        public CustomResolver()
        {
            this.defaultResolver = new DefaultAssemblyResolver();
        }

        public override AssemblyDefinition Resolve(AssemblyNameReference name)
        {
            AssemblyDefinition assembly = null;

            try
            {
                assembly = this.defaultResolver.Resolve(name);
            }
            catch (AssemblyResolutionException ex)
            {
                Runtime.Log(ex.Message);
            }

            return assembly;
        }

        public override AssemblyDefinition Resolve(AssemblyNameReference name, ReaderParameters parameters)
        {
            AssemblyDefinition assembly = null;

            try
            {
                assembly = this.defaultResolver.Resolve(name, parameters);
            }
            catch (AssemblyResolutionException ex)
            {
                Runtime.Log(ex.Message);
            }

            return assembly;
        }

        //private static void AddBuiltAssembliesToResolver(BaseAssemblyResolver resolver, string targetDir)
        //{
        //    var msymDirectories = Directory.EnumerateDirectories(targetDir, "*.mSYM", SearchOption.TopDirectoryOnly);
        //    if (msymDirectories.Any())
        //    {
        //        var msymDirectory = msymDirectories.FirstOrDefault();
        //        if (!string.IsNullOrEmpty(msymDirectory))
        //        {
        //            var allFiles = Directory.EnumerateFiles(msymDirectory, "*.dll", SearchOption.AllDirectories);

        //            var entries = from fileEntry in allFiles
        //                          select new FileInfo(fileEntry);

        //            foreach (var entry in entries)
        //            {
        //                resolver.AddSearchDirectory(entry.Directory.FullName);
        //            }
        //        }
        //    }
        //}

        private static void AddNetCorePathsToResolver(Context context, BaseAssemblyResolver resolver)
        {
            /*
            TargetFramework                =     net6.0-android
            RuntimeIdentifiers             =     android-arm;android-arm64;android-x86;android-x64
            RuntimeIdentifier              =     maccatalyst-x64
            */

            var dotNetDir = "";

            if (System.Runtime.InteropServices.RuntimeInformation.IsOSPlatform(System.Runtime.InteropServices.OSPlatform.OSX))
            {
                dotNetDir = "/usr/local/share/dotnet";
            }
            else if (System.Runtime.InteropServices.RuntimeInformation.IsOSPlatform(System.Runtime.InteropServices.OSPlatform.Windows))
            {
                dotNetDir = @"C:\Program Files\dotnet";
            }
            else if (System.Runtime.InteropServices.RuntimeInformation.IsOSPlatform(System.Runtime.InteropServices.OSPlatform.Linux))
            {
                dotNetDir = "/usr/share/dotnet";
            }

            Runtime.Log($".NET Core version: {context.NetCoreSdkVersion ?? "<Unknown>"}");
            Runtime.Log($"Runtime ID: {context.TargetRuntimeIdentifier ?? "<Unknown>"}");

            if (!string.IsNullOrEmpty(context.NetCoreSdkVersion))
            {
                var dotNetSdkDir = Path.Combine(dotNetDir, "sdk", context.NetCoreSdkVersion);
                if (Directory.Exists(dotNetSdkDir))
                {
                    resolver.AddSearchDirectory(dotNetSdkDir);
                }
            }

            // /usr/local/share/dotnet/shared/Microsoft.NETCore.App.app/<BundledNETCoreAppPackageVersion>/

            var runtimeIdentifier = context.TargetRuntimeIdentifier;
            if (!string.IsNullOrEmpty(runtimeIdentifier))
            {
                // this is in the form of "ios-arm64" or "maccatalyst-x64"
                runtimeIdentifier = runtimeIdentifier.ToLowerInvariant();
                var platformAndArch = runtimeIdentifier.Split('-');

                var dotNetPacksDir = Path.Combine(dotNetDir, "packs");
                if (Directory.Exists(dotNetPacksDir))
                {
                    Directory.EnumerateDirectories(dotNetPacksDir)
                        .Where(packDir => packDir.EndsWith(runtimeIdentifier) || packDir.EndsWith(platformAndArch[0]))
                        .ToList()
                        .ForEach(packDir => {
                            // nested directory structure is like this:
                            // <version>/[lib]/<TargetFramework>/*.dll
                            Directory.EnumerateDirectories(packDir)
                                .ToList()
                                .ForEach(packVersionDir => {
                                    var packLibDir = Path.Combine(packVersionDir, "lib");
                                    if (!Directory.Exists(packLibDir))
                                    {
                                        return;
                                    }
                                    Directory.EnumerateDirectories(packLibDir)
                                        .ToList()
                                        .ForEach(packLibTargetFrameworkDir => {
                                            resolver.AddSearchDirectory(packLibTargetFrameworkDir);

                                            Runtime.Log($"Added {packLibTargetFrameworkDir} to resolver");
                                        });
                                });
                        });
                }
            }
        }

        public static BaseAssemblyResolver CreateResolver(Context context)
        {
            var resolver = new DefaultAssemblyResolver();
            resolver.AddSearchDirectory(context.TargetFileOutputDir);

            var runtimeDir = System.Runtime.InteropServices.RuntimeEnvironment.GetRuntimeDirectory();
            resolver.AddSearchDirectory(runtimeDir);

            AddNetCorePathsToResolver(context, resolver);

            // ------------------------------
            // For iOS
            // ------------------------------

            // .NET 6+ and/or MAUI (via dotnet build)
            resolver.AddSearchDirectory(Path.Combine(context.TargetIntermediateOutputDir, "linked"));

            // via Mono
            resolver.AddSearchDirectory(Path.Combine(context.TargetIntermediateOutputDir, "mtouch-cache", "64", "3-Build"));
            resolver.AddSearchDirectory(Path.Combine(context.TargetIntermediateOutputDir, "mtouch-cache", "64", "Build"));
            resolver.AddSearchDirectory(Path.Combine(context.TargetIntermediateOutputDir, "mtouch-cache", "32", "3-Build"));
            resolver.AddSearchDirectory(Path.Combine(context.TargetIntermediateOutputDir, "mtouch-cache", "32", "Build"));
            resolver.AddSearchDirectory(Path.Combine(context.TargetIntermediateOutputDir, "mtouch-cache", "3-Build"));
            resolver.AddSearchDirectory(Path.Combine(context.TargetIntermediateOutputDir, "mtouch-cache", "Build"));

            // If device specific build directory is provided, some build artifacts
            // are located there, so use it to resolve dependencies.
            if (!string.IsNullOrEmpty(context.TargetDeviceSpecificIntermediateOutputDir) && Directory.Exists(context.TargetDeviceSpecificIntermediateOutputDir))
            {
                // .NET 6+ and/or MAUI (via dotnet build)
                resolver.AddSearchDirectory(Path.Combine(context.TargetDeviceSpecificIntermediateOutputDir, "android", "assets"));

                // via Mono
                resolver.AddSearchDirectory(Path.Combine(context.TargetDeviceSpecificIntermediateOutputDir, "mtouch-cache", "3-Build"));
                resolver.AddSearchDirectory(Path.Combine(context.TargetDeviceSpecificIntermediateOutputDir, "mtouch-cache", "Build"));
            }

            // ------------------------------
            // For Android
            // ------------------------------

            // .NET 6+ and/or MAUI (via dotnet build)
            resolver.AddSearchDirectory(Path.Combine(context.TargetIntermediateOutputDir, "android", "assets"));

            var linkedLibsPath = Path.Combine(context.TargetIntermediateOutputDir, context.TargetRuntimeIdentifier ?? "", "linked");
            if (Directory.Exists(linkedLibsPath))
            {
                resolver.AddSearchDirectory(linkedLibsPath);
            }
            else
            {
                resolver.AddSearchDirectory(Path.Combine(context.TargetIntermediateOutputDir, "android-arm64", "linked"));
                resolver.AddSearchDirectory(Path.Combine(context.TargetIntermediateOutputDir, "android-arm", "linked"));
                resolver.AddSearchDirectory(Path.Combine(context.TargetIntermediateOutputDir, "android-x64", "linked"));
                resolver.AddSearchDirectory(Path.Combine(context.TargetIntermediateOutputDir, "android-x86", "linked"));
            }

            // via Mono
            resolver.AddSearchDirectory(Path.Combine(context.TargetIntermediateOutputDir, "android", "assets"));
            resolver.AddSearchDirectory(Path.Combine(context.TargetIntermediateOutputDir, "linksrc"));

            var assetsDir = Path.Combine(context.TargetIntermediateOutputDir, "android", "assets");
            resolver.AddSearchDirectory(assetsDir);
            if (Directory.Exists(assetsDir))
            {
                try
                {
                    foreach (var subDir in Directory.EnumerateDirectories(assetsDir))
                    {
                        resolver.AddSearchDirectory(subDir);
                    }
                } catch (Exception) {}
            }

            return resolver;
        }
    }
}
