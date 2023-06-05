using System;
using System.IO;

namespace BugseePlugin.Symbols
{
    public sealed class Context
    {
        internal Context(
            string targetFile,
            string targetIntermediatePath,
            string targetProjectDir,
            string targetDeviceSpecificDir,
            string targetDeviceSpecificIntermediateDir,
            string netSdkVersion,
            string targetRuntimeIdentifier
        )
        {
            TargetProjectDir = targetProjectDir;
            TargetFile = targetFile;
            TargetFileOutputDir = Path.GetDirectoryName(targetFile);
            TargetIntermediateOutputDir = Path.IsPathRooted(targetIntermediatePath) ?
                                      targetIntermediatePath :
                                      Path.Combine(targetProjectDir, targetIntermediatePath);
            
            NetCoreSdkVersion = netSdkVersion;
            TargetRuntimeIdentifier = targetRuntimeIdentifier;

            Runtime.Log($"TargetFile: {TargetFile}");
            Runtime.Log($"TargetProjectDir: {TargetProjectDir}");
            Runtime.Log($"TargetFileOutputDir: {TargetFileOutputDir}");
            Runtime.Log($"TargetIntermediateOutputDir: {TargetIntermediateOutputDir}");
            Runtime.Log($"TargetDeviceSpecificOutputDir: {targetDeviceSpecificDir}");
            Runtime.Log($"TargetDeviceSpecificIntermediateOutputDir: {targetDeviceSpecificIntermediateDir}");
            Runtime.Log($".NET SDK version: {netSdkVersion}");
            Runtime.Log($"TargetRuntimeIdentifier: {targetRuntimeIdentifier}");

            // We use whitespace character as fallback for device-specific
            // build directories values. Hence, to make sure we were provided
            // with valid value, we should try to trim the provided string and
            // ensure it has not become empty
            if (!string.IsNullOrEmpty((targetDeviceSpecificDir ?? "").Trim()))
            {
                TargetDeviceSpecificOutputDir = Path.IsPathRooted(targetDeviceSpecificDir) ?
                                          targetDeviceSpecificDir :
                                          Path.Combine(targetProjectDir, targetDeviceSpecificDir);

                // If there is no such directory, ignore both final and
                // intermediate directories for device-specific build
                if (!Directory.Exists(TargetDeviceSpecificOutputDir))
                {
                    TargetDeviceSpecificOutputDir = null;
                    TargetDeviceSpecificIntermediateOutputDir = null;
                    return;
                }

                TargetDeviceSpecificIntermediateOutputDir = Path.IsPathRooted(targetDeviceSpecificIntermediateDir) ?
                                          targetDeviceSpecificIntermediateDir :
                                          Path.Combine(targetProjectDir, targetDeviceSpecificIntermediateDir);

                IsDeviceSpecificBuild = true;

                Runtime.Log($"TargetDeviceSpecificOutputDir: {TargetDeviceSpecificOutputDir}");
                Runtime.Log($"TargetDeviceSpecificIntermediateOutputDir: {TargetDeviceSpecificIntermediateOutputDir}");
            }

            Runtime.Log($"DeviceSpecificBuild: {IsDeviceSpecificBuild}");
        }

        public string GetOutputDirWithSymbols()
        {
            if (!string.IsNullOrEmpty(TargetDeviceSpecificOutputDir))
            {
                return TargetDeviceSpecificOutputDir;
            }

            return TargetFileOutputDir;
        }

        /// <summary>
        /// Gets the intermediate directory which is effective in the current
        /// context. Thus, if this is a device-specific build, target device
        /// directory will be returned. Otherwise, default intermediate path
        /// will be returned
        /// </summary>
        /// <returns></returns>
        public string GetIntermediateOutputDirWithSymbols()
        {
            if (!string.IsNullOrEmpty(TargetDeviceSpecificIntermediateOutputDir))
            {
                return TargetDeviceSpecificIntermediateOutputDir;
            }

            return TargetIntermediateOutputDir;
        }

        /// <summary>
        /// Path to the target build file. This is usually the primary
        /// executable for an appliation
        /// </summary>
        public string TargetFile { get; private set; }

        /// <summary>
        /// Full path to the directory where TargetFile is located
        /// </summary>
        public string TargetFileOutputDir { get; private set; }

        /// <summary>
        /// Full path to the intermeidate directory with intermediate build
        /// artifacts. This is usually the "obj/{FLAVOUR}" directory in
        /// within project directory
        /// </summary>
        public string TargetIntermediateOutputDir { get; private set; }

        /// <summary>
        /// Full path to the directory where project files are located. This
        /// is the root path of the project.
        /// </summary>
        public string TargetProjectDir { get; private set; }

        /// <summary>
        /// Full path to the directory where device-specific build artifacts
        /// are stored after build.
        /// </summary>
        public string TargetDeviceSpecificOutputDir { get; private set; }

        /// <summary>
        /// ull path to the directory where device-specific intermediate
        /// build artifacts are stored during build
        /// </summary>
        public string TargetDeviceSpecificIntermediateOutputDir { get; private set; }

        /// <summary>
        /// Version of the .NET Core SDK which is used to build the project
        /// </summary>
        public string NetCoreSdkVersion { get; set; } = null;

        /// <summary>
        /// Target runtime identifier which is used to build the project
        /// </summary>
        public string TargetRuntimeIdentifier { get; set; } = null;

        /// <summary>
        /// Format of the debug symbols which should be emitted as the result
        /// of symbols collection and transform.
        /// </summary>
        public string TargetDebugSymbolFormat { get; set; } = "bmf";

        public bool IsDeviceSpecificBuild { get; private set; } = false;

        public AssemblyData TargetAssemblyData { get; set; } = null;

        public string GetExecArgumentsString()
        {
            return $"{this.TargetFile}:::" +
                $"{this.TargetIntermediateOutputDir}:::" +
                $"{this.TargetProjectDir}:::" +
                $"{this.TargetDeviceSpecificOutputDir ?? " "}:::" +
                $"{this.TargetDeviceSpecificIntermediateOutputDir ?? " "}:::" +
                $"{this.NetCoreSdkVersion ?? " "}:::" +
                $"{this.TargetRuntimeIdentifier ?? " "}";
        }
    }
}
