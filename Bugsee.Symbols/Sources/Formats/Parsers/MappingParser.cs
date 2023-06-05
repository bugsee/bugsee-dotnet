using System;
using Mono.Cecil;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Mono.Cecil.Cil;
using System.Reflection;
using BugseePlugin.Symbols.SymbolsCollection;

namespace BugseePlugin.Symbols.Formats.Parsers
{
    internal class MappingParser : BaseParser<Mapping.Mapping>
    {
        private const int MAPPING_VERSION = 1;
        private const string MAPPING_ARCH = ".net";

        private Mapping.Mapping mapping = null;

        internal MappingParser(SymbolEntry symbolEntry) : base(symbolEntry) { }

        protected override Mapping.Mapping GetResult()
        {
            return mapping;
        }

        protected override void BeforeParse()
        {
            mapping = new Mapping.Mapping()
            {
                ModuleId = this.Assembly.MainModule.Mvid.ToString("N"),
                Version = MAPPING_VERSION,
                ModuleName = this.Assembly.Name.Name,
                ModuleVersion = this.Assembly.Name.Version.ToString(),
                ModuleArch = MAPPING_ARCH,
                ModuleSignatures = this.SymbolEntry.GetUUIDs()
            };
        }

        protected override void MethodProcessingCallback(MethodDefinition method, MethodDefinition containingMember, IEnumerable<SequencePointWithFile> managedSequencePoints, IEnumerable<SequencePointNativeMap> nativeSequencePoints)
        {
            var signatures = GetMethodSignatures(method, containingMember);
            var signature = signatures.First();

            // We need this check because when we extract async methods
            // we also go over async attributes, which bring us async
            // method definition ahead its declaration in a
            // compiler-generated nested type. Later, when we process
            // that nested type, we encounter that method again. Thus,
            // we add this existence check below
            if (!mapping.Methods.ContainsKey(signature))
            {
                var mappingMethod = new Mapping.MappingMethod();

                mappingMethod.Signatures.AddRange(signatures);

                foreach (var entry in managedSequencePoints)
                {
                    var fileIndex = mapping.Files.IndexOf(entry.FileName);
                    if (fileIndex < 0)
                    {
                        fileIndex = mapping.Files.Count;
                        mapping.Files.Add(entry.FileName);
                    }

                    var mappingSequencePoint = new Mapping.MappingSequencePoint()
                    {
                        Offset = entry.Offset,
                        LineNumber = entry.LineNumber,
                        FileIndex = fileIndex,
                    };

                    mappingMethod.ManagedSequencePoints.Add(mappingSequencePoint);
                }

                if (nativeSequencePoints != null)
                {
                    foreach (var entry in nativeSequencePoints)
                    {
                        mappingMethod.NativeSequencePoints.Add(new Mapping.MappingSequencePointNativeMap(entry.ILOffset, entry.NativeOffset));
                    }
                }

                mapping.Methods.Add(signature, mappingMethod);
            }
        }

        protected override void ModuleProcessingCallback(ModuleDefinition module)
        {
            // Ignore modules
        }
    }
}
