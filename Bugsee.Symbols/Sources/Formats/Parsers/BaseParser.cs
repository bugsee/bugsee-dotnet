using System;
using Mono.Cecil;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using BugseePlugin.Symbols.SymbolsCollection;
using Mono.Cecil.Cil;
using System.Reflection;
using System.Text.RegularExpressions;

namespace BugseePlugin.Symbols.Formats.Parsers
{
    internal abstract class BaseParser<T> : IDebugSymbolsFormatParser where T : class
    {
        private readonly Regex staticLambdaRegex = new Regex("[/\\.]+<>c[/\\.]+", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private readonly Regex nestingSeparatorsRegex = new Regex("[\\+/]+", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        // de-mangle lambda
        // frame_trace = re.sub(r'(.*)<(\w*)>b__\w+(.*)', '\g<1>\g<2>\g<3>', frame_trace)
        // de-mangle async with generics
        // frame_trace = re.sub(r'(.*(?:[+/]+))<(\w*|[<>]*)>d(?:__)*\d*(`\d+\[[\w, ]+\])(?:\.MoveNext)(.*)', '\g<1>\g<2>\g<3>\g<4>', frame_trace)  # noqa
        // de-mangle async
        // frame_trace = re.sub(r'(.*(?:[+/]+))<(\w*|[<>]*)>d(?:__)*\d*(?:\.MoveNext)(.*)', '\g<1>\g<2>\g<3>', frame_trace)  # noqa
        // de-mangle lambda display class
        // frame_trace = re.sub(r'(.*)<(?:[^<>]*)>c__DisplayClass\w+(.*)', '\g<1><Closure>\g<2>', frame_trace)
        // de-mangle nested method
        // frame_trace = re.sub(r'<>c\.<([^>]+)>g__([^|]+)\|\d_\d', '\g<1>+\g<2>', frame_trace)

        protected sealed class MethodData
        {
            public static MethodData Read(BinaryReader reader)
            {
                var hasDebugData = reader.ReadVariableIntInverse() != 0;
                var dataSize = reader.ReadVariableIntInverse();
                var dataEnd = reader.BaseStream.Position + dataSize;

                var seqPoints = new List<SeqPoint>();
                SeqPoint prev = null;
                while (reader.BaseStream.Position < dataEnd)
                {
                    var seqPoint = SeqPoint.Read(reader, prev, hasDebugData);
                    seqPoints.Add(seqPoint);
                    prev = seqPoint;
                }

                if (reader.BaseStream.Position != dataEnd)
                    throw new Exception("Read more seq point than expected.");

                return new MethodData() { SequencePoints = seqPoints };
            }

            public bool TryGetILOffset(int nativeOffset, out int ilOffset)
            {
                ilOffset = 0;

                SeqPoint prev = null;

                foreach (var seqPoint in SequencePoints)
                {
                    if (seqPoint.NativeOffset > nativeOffset)
                        break;

                    prev = seqPoint;
                }

                if (prev == null)
                {
                    return false;
                }

                ilOffset = prev.ILOffset;

                return true;
            }

            public List<SeqPoint> SequencePoints { get; private set; }
        }

        protected sealed class SeqPoint
        {
            public readonly int ILOffset;
            public readonly int NativeOffset;

            public SeqPoint(int ilOffset, int nativeOffset)
            {
                ILOffset = ilOffset;
                NativeOffset = nativeOffset;
            }

            public static SeqPoint Read(BinaryReader reader, SeqPoint prev, bool hasDebug)
            {
                var ilOffset = reader.ReadVariableZigZagInt();
                var nativeOffset = reader.ReadVariableZigZagInt();

                // Respect delta encoding
                if (prev != null)
                {
                    ilOffset += prev.ILOffset;
                    nativeOffset += prev.NativeOffset;
                }

                // Read everything to ensure the buffer position is at the end of the seq point data.
                if (hasDebug)
                {
                    var flags = reader.ReadVariableIntInverse(); // flags
                    // var offset = reader.ReadVariableIntInverse(); // offset

                    var next_length = reader.ReadVariableIntInverse();
                    for (var i = 0; i < next_length; ++i)
                    {
                        var b = reader.ReadVariableIntInverse();
                    }
                }

                return new SeqPoint(ilOffset, nativeOffset);
            }
        }

        protected sealed class SeqPointInfo
        {
            private Dictionary<Tuple<int, int>, MethodData> dataByIds;
            private Dictionary<int, MethodData> dataByTokens;

            public static SeqPointInfo Read(string path)
            {
                using (var reader = new BinaryReader(File.Open(path, FileMode.Open)))
                {
                    var dataByIds = new Dictionary<Tuple<int, int>, MethodData>();
                    var dataByTokens = new Dictionary<int, MethodData>();

                    var methodCount = reader.ReadVariableIntInverse();

                    for (var i = 0; i < methodCount; ++i)
                    {
                        var methodToken = reader.ReadVariableIntInverse();
                        var methodIndex = reader.ReadVariableIntInverse();
                        var methodId = new Tuple<int, int>(methodToken, methodIndex);

                        var methodData = MethodData.Read(reader);

                        dataByIds.Add(methodId, methodData);

                        if (!dataByTokens.ContainsKey(methodToken))
                        {
                            dataByTokens.Add(methodToken, methodData);
                        }
                    }

                    return new SeqPointInfo { dataByIds = dataByIds, dataByTokens = dataByTokens };
                }
            }

            public int GetILOffset(int methodToken, uint methodIndex, int nativeOffset)
            {
                MethodData methodData;
                if (methodIndex == 0xffffff)    // Exit IL offset
                {
                    if (!dataByTokens.TryGetValue(methodToken, out methodData))
                        throw new Exception(string.Format("Could not find data for method token {0:X}", methodToken));
                }
                else
                {
                    var methodId = new Tuple<int, int>(methodToken, (int)methodIndex);
                    if (!dataByIds.TryGetValue(methodId, out methodData))
                        throw new Exception(string.Format("Could not find data for method token {0:X} with index {1:X}", methodToken, methodIndex));
                }

                if (!methodData.TryGetILOffset(nativeOffset, out int ilOffset))
                    throw new Exception("Could not retrieve IL offset");

                return ilOffset;
            }

            public MethodData GetMethodByToken(int methodToken)
            {
                if (dataByTokens.ContainsKey(methodToken))
                {
                    return dataByTokens[methodToken];
                }

                return null;
            }

            public void Merge(SeqPointInfo spi)
            {
                foreach (var item in spi.dataByTokens)
                {
                    if (!this.dataByTokens.ContainsKey(item.Key))
                    {
                        this.dataByTokens.Add(item.Key, item.Value);
                    }
                    else
                    {
                        var spiMethodData = item.Value;
                        var thisMethodData = this.dataByTokens[item.Key];

                        foreach (var sp in spiMethodData.SequencePoints)
                        {
                            if (thisMethodData.SequencePoints.Any(a => a.NativeOffset == sp.NativeOffset))
                            {
                                continue;
                            }

                            thisMethodData.SequencePoints.Add(sp);
                        }
                    }
                }

                foreach (var item in spi.dataByIds)
                {
                    if (!this.dataByIds.ContainsKey(item.Key))
                    {
                        this.dataByIds.Add(item.Key, item.Value);
                    }
                    else
                    {
                        var spiMethodData = item.Value;
                        var thisMethodData = this.dataByIds[item.Key];

                        foreach (var sp in spiMethodData.SequencePoints)
                        {
                            if (thisMethodData.SequencePoints.Any(a => a.NativeOffset == sp.NativeOffset))
                            {
                                continue;
                            }

                            thisMethodData.SequencePoints.Add(sp);
                        }
                    }
                }
            }
        }

        protected sealed class SequencePointWithFile
        {
            internal SequencePointWithFile(string fileName, int lineNumber, int offset)
            {
                FileName = fileName;
                LineNumber = lineNumber;
                Offset = offset;
            }

            public string FileName { get; private set; }
            public int LineNumber { get; private set; }
            public int Offset { get; private set; }
        }

        protected sealed class SequencePointNativeMap
        {
            internal SequencePointNativeMap(int ilOffset, int nativeOffset)
            {
                ILOffset = ilOffset;
                NativeOffset = nativeOffset;
            }

            public int ILOffset { get; private set; }
            public int NativeOffset { get; private set; }
        }


        protected SeqPointInfo aotData = null;


        protected BaseParser(SymbolEntry symbolEntry)
        {
            this.SymbolEntry = symbolEntry;
        }

        public T ParseSymbols()
        {
            var assemblyFullPath = this.SymbolEntry.AssemblyPath;

            using (var asmStream = new FileStream(assemblyFullPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                LoadManagedAssemblyDefinition(asmStream, assemblyFullPath);

                if (Assembly == null)
                {
                    return null;
                }

                LoadMSymData();

                BeforeParse();

                foreach (ModuleDefinition module in this.Assembly.Modules)
                {
                    BeforeModuleParse(module);
                    ModuleProcessingCallback(module);
                    ProcessTypesForModule(module.Types);
                    AfterModuleParse(module);
                }

                AfterParse();

                try
                {
                    Assembly.Dispose();
                }
                finally
                {
                    Assembly = null;
                }
            }

            return GetResult();
        }

        IDebugSymbolsFormatEntry IDebugSymbolsFormatParser.ParseSymbols()
        {
            return (IDebugSymbolsFormatEntry)this.ParseSymbols();
        }

        protected virtual void BeforeParse() { }
        protected virtual void AfterParse() { }
        protected virtual void BeforeModuleParse(ModuleDefinition module) { }
        protected virtual void AfterModuleParse(ModuleDefinition module) { }
        protected virtual void BeforeTypeParse(TypeDefinition type) { }
        protected virtual void AfterTypeParse(TypeDefinition type) { }

        protected abstract T GetResult();

        protected abstract void ModuleProcessingCallback(ModuleDefinition module);

        protected abstract void MethodProcessingCallback(
            MethodDefinition method,
            MethodDefinition containingMember,
            IEnumerable<SequencePointWithFile> managedSequencePoints,
            IEnumerable<SequencePointNativeMap> nativeSequencePoints
        );


        #region Data loading

        private void LoadManagedAssemblyDefinition(Stream assemblyStream, String assemblyFullPath)
        {
            try
            {
                var readerParameters = new ReaderParameters(ReadingMode.Immediate);
                readerParameters.ReadSymbols = true;
                readerParameters.ReadWrite = false;
                readerParameters.AssemblyResolver = Runtime.AssemblyResolver;

                this.Assembly = AssemblyDefinition.ReadAssembly(assemblyStream, readerParameters);
            }
            catch (SymbolsNotFoundException)
            {
                Runtime.Log($"Assembly \"{assemblyFullPath}\" does not have debug information. Skipping.");
            }
            catch (Exception e)
            {
                Runtime.Log($"Failed to load {assemblyFullPath}. Error message follows: {e.Message}");
            }
        }

        private bool LoadMSymData()
        {
            var msymPath = this.SymbolEntry.MsymPath;

            if (!string.IsNullOrEmpty(msymPath))
            {
                this.aotData = SeqPointInfo.Read(msymPath);
            }

            return true;
        }

        #endregion

        private string CleanFullName(string methodName, bool simpleClean)
        {
            // Here we perform replacements to align the full member name with the one
            // created by the runtime when cunstructing the stack trace

            if (!simpleClean)
            {
                // In some cases, static lambda is stripped from the full
                // method name. Hence, we emulate such state by stripping
                // it from the full member name
                methodName = staticLambdaRegex.Replace(methodName, ".");
            }

            // Replace all nesting separators with dot (.) for consistency
            methodName = nestingSeparatorsRegex.Replace(methodName, ".");

            return methodName;
        }

        private string GetCleanMemberName(MemberReference member, bool includeGenericParams = false)
        {
            if (member is GenericInstanceType genericType)
            {
                var strippedGenerics = genericType.ElementType?.FullName;
                if (!string.IsNullOrEmpty(strippedGenerics))
                {
                    return strippedGenerics;
                }
            }

            var memberName = member.Name;

            if (includeGenericParams && member is MethodDefinition methodDef)
            {
                if (methodDef.HasGenericParameters)
                {
                    var genericParamsStr = string.Join(",", methodDef.GenericParameters?.Select(gp => gp.Name));
                    memberName = $"{memberName}[{genericParamsStr}]";
                }
            }

            return memberName;
        }

        private string GetTypeFullName(TypeReference type)
        {
            if (type is GenericInstanceType genericType)
            {
                var strippedGenerics = genericType.ElementType?.FullName;
                if (!string.IsNullOrEmpty(strippedGenerics))
                {
                    return strippedGenerics;
                }
            }

            return type.FullName;
        }

        private string GetAnonymousParameterString(ParameterDefinition parameter)
        {
            // Use "j__" for anonymous type parameters,
            // as defined in https://github.com/dotnet/roslyn/blob/master/src/Compilers/CSharp/Portable/Symbols/Synthesized/GeneratedNameKind.cs
            //
            // Deprecated_AnonymousTypeTypeParameter = 'j',
            //

            var type = parameter.ParameterType.Resolve();
            var fieldsString = string.Join(",", type.Properties.Select(p => $"<{p.Name}>j__TPar"));

            return $"{type.Name}[{fieldsString}] {parameter.Name}";
        }

        private string GetMethodParametersString(MethodDefinition method)
        {
            return string.Join(", ", method.Parameters.Select(p =>
            {
                var parameterType = p.ParameterType;
                var typeFullName = p.ParameterType.FullName;

                if (typeFullName.Contains("f__AnonymousType"))
                {
                    return GetAnonymousParameterString(p);
                }

                return $"{GetTypeFullName(p.ParameterType)} {p.Name}";
            }));
        }

        protected IEnumerable<string> GetMethodSignatures(MethodDefinition method, MethodDefinition containingMember = null)
        {
            var signatures = new List<string>();

            var paramsStr = GetMethodParametersString(method);
            var fullMethodName = $"{GetTypeFullName(method.DeclaringType)}.{GetCleanMemberName(method, containingMember == null)}";

            var signature1 = $"{CleanFullName(fullMethodName, true)} ({paramsStr})";
            var signature2 = $"{CleanFullName(fullMethodName, false)} ({paramsStr})";

            signatures.Add(signature1);

            if (!signatures.Contains(signature2))
            {
                signatures.Add(signature2);
            }

            if (containingMember != null)
            {
                var containingMemberParamsStr = GetMethodParametersString(containingMember);
                var containingMemberFullMethodName = $"{GetTypeFullName(containingMember.DeclaringType)}.{GetCleanMemberName(containingMember, true)}";
                var signature3 = $"{CleanFullName(containingMemberFullMethodName, true)} ({containingMemberParamsStr})";
                if (!signatures.Contains(signature3))
                {
                    signatures.Add(signature3);
                }
                var signature4 = $"{CleanFullName(containingMemberFullMethodName, false)} ({containingMemberParamsStr})";
                if (!signatures.Contains(signature4))
                {
                    signatures.Add(signature4);
                }
            }

            return signatures;
        }

        private MethodDebugInformation GetMethodDebugInformation(MethodDefinition md)
        {
            MethodDebugInformation mdi = null;

            try
            {
                mdi = md.DebugInformation;
            }
            catch
            {
            }

            // By unknown reason, approach above can throw DisposedException
            // whereas internal object is not disposed, so, we use reflection
            // to extract private field directly instead. This is hack, yes,
            // but for good :)

            if (mdi == null)
            {
                var type = typeof(MethodDefinition);

                try
                {
                    var fi = type.GetField("debug_info", BindingFlags.Instance | BindingFlags.NonPublic |
                                        BindingFlags.Public | BindingFlags.Static);

                    mdi = fi.GetValue(md) as MethodDebugInformation;
                }
                catch
                {
                }
            }

            return mdi;
        }

        private void ProcessTypesForModule(IEnumerable<TypeDefinition> types, MethodDefinition containingMember = null)
        {
            foreach (var type in types)
            {
                if (type.Name == "<Module>")
                {
                    continue;
                }

                foreach (var method in type.Methods)
                {
                    var methodDebugInfo = GetMethodDebugInformation(method);

                    if (methodDebugInfo == null)
                    {
                        // No debug information for the method? Skip it.
                        continue;
                    }

                    try
                    {
                        if (!methodDebugInfo.HasSequencePoints)
                        {
                            var asyncMethod = GetAsyncMethod(method);
                            if (asyncMethod?.ConstructorArguments?.Count == 1)
                            {
                                var ctorArg = asyncMethod.ConstructorArguments[0];

                                if (ctorArg.Value is TypeDefinition asyncType)
                                {
                                    ProcessTypesForModule(new TypeDefinition[] { asyncType }, method);
                                }
                            }

                            continue;
                        }
                    }
                    catch
                    {
                        // Cecil fails on some types. Just ignore them for now.
                        continue;
                    }

                    var methodToken = method.MetadataToken.ToInt32();
                    var aotMethodData = aotData?.GetMethodByToken(methodToken);
                    var rawManagedPoints = methodDebugInfo.SequencePoints.Where(managedSP => !managedSP.IsHidden).OrderBy(managedSP => managedSP.Offset);
                    var managedPoints = GetManagedSequencePoints(rawManagedPoints);
                    var nativePoints = GetSequencePointNativeMap(aotMethodData?.SequencePoints);

                    MethodProcessingCallback(method, containingMember, managedPoints, nativePoints);
                }

                if (type.HasNestedTypes)
                {
                    ProcessTypesForModule(type.NestedTypes);
                }
            }
        }

        private IEnumerable<SequencePointNativeMap> GetSequencePointNativeMap(IEnumerable<SeqPoint> sequencePoints)
        {
            return sequencePoints?.Select(nativeSP => new SequencePointNativeMap(nativeSP.ILOffset, nativeSP.NativeOffset));
        }

        private IEnumerable<SequencePointWithFile> GetManagedSequencePoints(IEnumerable<SequencePoint> managedPoints)
        {
            return managedPoints.Select(msp => new SequencePointWithFile(msp.Document.Url, msp.StartLine, msp.Offset));
        }

        private CustomAttribute GetAsyncMethod(MethodDefinition method)
        {
            if (!method.HasCustomAttributes)
            {
                return null;
            }

            return method.CustomAttributes.FirstOrDefault(l =>
               l.AttributeType.Name == "AsyncStateMachineAttribute" && l.AttributeType.Namespace == "System.Runtime.CompilerServices");
        }

        protected SymbolEntry SymbolEntry { get; private set; } = null;
        protected AssemblyDefinition Assembly { get; private set; } = null;
    }
}
