using System;
using System.IO;
using BugseePlugin.Symbols.FileSystem;
using BugseePlugin.Symbols.Networking;
using System.Threading.Tasks;
using Microsoft.Build.Framework;
using System.Linq;
using System.Collections.Generic;
using BugseePlugin.Symbols.Sources.Cache;
using System.Diagnostics;
using System.Security.Policy;
using System.Runtime.InteropServices;

namespace BugseePlugin.Symbols.Tasks
{
    [Serializable]
    public class UploadSymbols : Microsoft.Build.Utilities.Task
    {
        public ITaskItem BinDir { get; set; }
        public ITaskItem TargetFile { get; set; }
        public ITaskItem TargetProject { get; set; }
        public ITaskItem TargetProjectDir { get; set; }
        public ITaskItem TargetIntermediatePath { get; set; }

        public ITaskItem NetCoreSdkVersion { get; set; }
        public ITaskItem TargetRuntimeIdentifier { get; set; }

        // Properties below are required for device-specific builds
        public ITaskItem TargetDeviceSpecificOutputPath { get; set; }
        public ITaskItem TargetDeviceSpecificIntermediateOutputPath { get; set; }


        public override bool Execute()
        {
            var context = new Context(
                TargetFile?.ItemSpec,
                TargetIntermediatePath?.ItemSpec,
                TargetProjectDir?.ItemSpec,
                TargetDeviceSpecificOutputPath?.ItemSpec ?? " ",
                TargetDeviceSpecificIntermediateOutputPath?.ItemSpec ?? " ",
                NetCoreSdkVersion?.ItemSpec ?? "",
                TargetRuntimeIdentifier?.ItemSpec ?? ""
            );

            ExecRunner(BinDir?.ItemSpec, context);

            return true;
        }

        private void ExecRunner(string libDir, Context context)
        {
            if (string.IsNullOrEmpty(libDir))
            {
                Runtime.LogWarning("{libDir} param is missing. Symbols collection was cancelled.");
                return;
            }

            if (string.IsNullOrEmpty(context.TargetFile))
            {
                Runtime.LogWarning("{targetFile} param is missing. Symbols collection was cancelled.");
                return;
            }

            if (string.IsNullOrEmpty(context.TargetIntermediateOutputDir))
            {
                Runtime.LogWarning("{intermediatePath} param is missing. Symbols collection was cancelled.");
                return;
            }

            if (string.IsNullOrEmpty(context.TargetProjectDir))
            {
                Runtime.LogWarning("{projectDir} param is missing. Symbols collection was cancelled.");
                return;
            }

            // try to start the dedicated tool first. If that failsm
            // switch to running the symbols collection routines
            // internally
            if (!TryToRunStandaloneTool(libDir, context))
            {
                Runtime.Log($"Collecting symbols in-process");

                var task = System.Threading.Tasks.Task.Factory.StartNew(() =>
                {
                    try
                    {
                        var runner = new Runner();
                        runner.Execute(context);
                    }
                    catch (Exception e)
                    {
                        Log.LogWarning(e.Message);
                    }
                });

                // we give our code 10 minutes to complete its job
                task.Wait(TimeSpan.FromMinutes(10));
            }
        }

        private bool TryToRunStandaloneTool(string libDir, Context context)
        {
            var bintoolName = GetBintoolName();
            if (string.IsNullOrEmpty(bintoolName))
            {
                return false;
            }

            Runtime.Log($"Starting symbols collection tool");

            var symtoolPath = Path.Combine(libDir, "symtool.dll");
            var psi = new ProcessStartInfo
            {
                FileName = "dotnet",
                Arguments =  $"\"{symtoolPath}\" \"{context.GetExecArgumentsString()}\"",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false
            };

            try
            {
                using (var p = Process.Start(psi))
                {
                    p.OutputDataReceived += (object sender, DataReceivedEventArgs e) => LogMessage(e.Data);
                    p.ErrorDataReceived += (object sender, DataReceivedEventArgs e) => LogMessage(e.Data, true);

                    p.BeginOutputReadLine();
                    p.BeginErrorReadLine();

                    p.WaitForExit();
                }

                return true;
            }
            catch (Exception e)
            {
                Log.LogWarning(e.Message);
            }

            return false;
        }

        private void LogMessage(string msg, bool isWarn = false)
        {
            try
            {
                if (isWarn)
                {
                    Log.LogWarning(msg);
                }
                else
                {
                    Log.LogMessage(msg);
                }
            }
            catch
            {
                if (isWarn)
                {
                    Console.Error.WriteLine(msg);
                }
                else
                {
                    Console.WriteLine(msg);
                }
            }
        }

        private string GetBintoolName()
        {
            var ext = "";
            var os = "";
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                os = "win";
                ext = ".exe";
            }
            else if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
            {
                os = "linux";
            }
            else if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
            {
                os = "osx";
            }

            var arch = "";
            switch (RuntimeInformation.OSArchitecture)
            {
                case Architecture.X64:
                    arch = "x64";
                    break;

                case Architecture.X86:
                    arch = "x86";
                    break;

                case Architecture.Arm64:
                    arch = "arm64";
                    break;

                default:
                    return "";
            }

            return $"symtool-{os}-{arch}{ext}";
        }
    }
}
