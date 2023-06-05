using System;
using Mono.Cecil;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Mono.Cecil.Cil;
using System.Reflection;
using BugseePlugin.Symbols.SymbolsCollection;
using BugseePlugin.Symbols.Formats.Bsf;

namespace BugseePlugin.Symbols.Formats.Parsers
{
    internal sealed class BsfParser : BaseParser<Bsf.Bsf>
    {
        private Bsf.Bsf bsf = null;
        private BsfModule bsfModule = null;

        public BsfParser(SymbolEntry symbolEntry) : base(symbolEntry) { }

        protected override void BeforeParse()
        {
            bsf = new Bsf.Bsf()
            {
                Version = 1,
                PlatformType = BsfPlatformType.Xamarin
            };
        }

        protected override void AfterParse()
        {
            bsfModule = null;
        }

        protected override Bsf.Bsf GetResult()
        {
            return bsf;
        }

        protected override void ModuleProcessingCallback(ModuleDefinition module)
        {
            bsfModule = new BsfModule()
            {
                // TODO: Add a way to specify another type
                Target = BsfModuleTargetType.Ios,
                Architecture = BsfModuleArchitecture.DotNet,
                Id = SymbolEntry.GetUUID(),
                Name = this.Assembly.Name.FullName
            };

            bsf.Modules.Add(bsfModule);
        }

        protected override void AfterModuleParse(ModuleDefinition module)
        {
            bsfModule.SequencePoints.Sort();
        }

        protected override void MethodProcessingCallback(MethodDefinition method, MethodDefinition alternateMethod, IEnumerable<SequencePointWithFile> managedSequencePoints, IEnumerable<SequencePointNativeMap> nativeSequencePoints)
        {
            var methodSignature = GetMethodSignatures(method).First();
            var methodToken = method.MetadataToken.ToInt32();

            var bsfMethod = new BsfMethod()
            {
                Token = methodToken,
                Name = methodSignature
            };

            var methodIndex = bsfModule.Methods.IndexOf(bsfMethod);
            if (methodIndex < 0)
            {
                bsfModule.Methods.Add(bsfMethod);
            }

            foreach (var sequencePointWithFile in managedSequencePoints)
            {
                var fileIndex = bsfModule.Files.IndexOf(sequencePointWithFile.FileName);
                if (fileIndex < 0)
                {
                    fileIndex = bsfModule.Files.Count;
                    bsfModule.Files.Add(sequencePointWithFile.FileName);
                }

                bsfModule.SequencePoints.Add(new BsfSequencePoint
                {
                    LineNumber = sequencePointWithFile.LineNumber,
                    Offset = sequencePointWithFile.Offset,
                    MethodToken = methodToken,
                    FileIndex = fileIndex
                });
            }
        }
    }
}
