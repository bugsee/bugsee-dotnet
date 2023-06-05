using System;
using System.Collections.Generic;
using System.Reflection;
using Mono.Cecil;
using System.Linq;
using System.IO;
using BugseePlugin.Symbols.FileSystem;

namespace BugseePlugin.Symbols
{
    internal sealed class Runtime
    {
        private static BaseAssemblyResolver customResolver;


        public static bool IsDebugBuild
        {
            get
            {
#if DEBUG
                return true;
#else
                return false;
#endif
            }
        }

        /// <summary>
        /// Forces referenced Mono.Cecil assemblies loading. Used as hack
        /// to force libraries loading. Otherwise, neither Mono.Cecil.Pdb nor
        /// Mono.Cecil.Mdd assemblies will not be found and internal type
        /// lookup will fail.
        /// </summary>
        public static void LoadCecilAssemblies()
        {
#pragma warning disable CS0168 // Variable is declared but never used
            Mono.Cecil.Pdb.NativePdbReaderProvider nrd;
            Mono.Cecil.Mdb.MdbReaderProvider mrd;
#pragma warning restore CS0168 // Variable is declared but never used
        }

        public static void SetAssemblyResolver(BaseAssemblyResolver resolver)
        {
            customResolver = resolver;
        }

        public static BaseAssemblyResolver AssemblyResolver
        {
            get => customResolver;
        }

        public static AssemblyData ReadAssemblyData(string assemblyPath, bool readBugseeOptions = true)
        {
            var targetAssemblyData = new AssemblyData();

            try
            {
                using (var asmStream = new FileStream(assemblyPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    var readOptions = new ReaderParameters(ReadingMode.Immediate);
                    readOptions.ReadSymbols = false;
                    readOptions.ReadWrite = false;
                    readOptions.AssemblyResolver = customResolver;

                    try
                    {
                        var assembly = AssemblyDefinition.ReadAssembly(asmStream, readOptions);
                        FillAssemblyVersionInfo(assembly, targetAssemblyData);

                        if (readBugseeOptions)
                        {
                            FillBugseeAssemblyOptions(assembly, targetAssemblyData);
                        }
                    }
                    catch (Exception ex)
                    {
                        LogWarning(ex.Message);
                    }
                }
            }
            catch (Exception ex)
            {
                LogWarning(ex.Message);
            }

            return targetAssemblyData;
        }

        public static void FillBugseeAssemblyOptions(AssemblyDefinition assembly, AssemblyData targetAssemblyData)
        {
            targetAssemblyData.CustomData = new Dictionary<string, string>();

            if (assembly?.HasCustomAttributes ?? false)
            {
                var attr = assembly.CustomAttributes.FirstOrDefault(a => a.AttributeType.Name == "BugseeAppTokenAttribute");
                if (attr?.HasConstructorArguments ?? false)
                {
                    var arg = attr.ConstructorArguments.FirstOrDefault();
                    if (arg.Value is string strValue)
                    {
                        targetAssemblyData.BugseeApplicationToken = strValue.ToString();
                    }
                }

                attr = assembly.CustomAttributes.FirstOrDefault(a => a.AttributeType.Name == "BugseeSymbolsHandlingOptions");
                if (attr?.HasConstructorArguments ?? false)
                {
                    foreach (var ctorArg in attr.ConstructorArguments)
                    {
                        var argValue = ctorArg.Value;

                        if ((argValue is String ctorArgStrValue) && !string.IsNullOrEmpty(ctorArgStrValue))
                        {
                            var equalSignPos = ctorArgStrValue.IndexOf('=');

                            if (equalSignPos > -1)
                            {
                                var key = ctorArgStrValue.Substring(0, equalSignPos).Trim();
                                var val = ctorArgStrValue.Substring(equalSignPos + 1).Trim();

                                targetAssemblyData.CustomData.Add(key, val);
                            }
                        }
                        else if (argValue is CustomAttributeArgument[] argNestedValues)
                        {
                            foreach (var nestedArg in argNestedValues)
                            {
                                var strValue = (string)nestedArg.Value;

                                if (!string.IsNullOrEmpty(strValue))
                                {
                                    var equalSignPos = strValue.IndexOf('=');

                                    if (equalSignPos > -1)
                                    {
                                        var key = strValue.Substring(0, equalSignPos).Trim();
                                        var val = strValue.Substring(equalSignPos + 1).Trim();

                                        targetAssemblyData.CustomData.Add(key, val);
                                    }
                                }
                            }
                        }
                    }

                }
            }
        }

        private static void FillAssemblyVersionInfo(AssemblyDefinition assembly, AssemblyData assemblyData)
        {
            var assemblyGuid = assembly.MainModule.Mvid;
            var assemblyVersion = assembly.Name.Version;

            assemblyData.Uuid = assemblyGuid.ToString("N");
            assemblyData.Version = assemblyVersion.ToString();
            assemblyData.Build = assemblyVersion.Build.ToString();
        }

        public static void WaitInput()
        {
            if (IsDebugBuild)
            {
                Console.Read();
            }
        }

        public static void Log(string message)
        {
            Console.WriteLine(message);
        }

        public static void LogWarning(string message)
        {
            Console.Error.WriteLine(message);
        }
    }
}
