using System;
using System.IO;
using System.Linq;

namespace BugseePlugin.Symbols.Formats.Bsf.IO
{
    internal sealed class BsfReader
    {
        public Bsf Read(string fullPath)
        {
            using (var stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                return this.Read(stream);
            }
        }

        public Bsf Read(Stream stream)
        {
            using (var reader = new BinaryReader(stream))
            {
                reader.BaseStream.Seek(0, SeekOrigin.Begin);

                var bsf = new Bsf();

                ReadHeader(ref bsf, reader);
                ReadModules(ref bsf, reader);

                return bsf;
            }
        }

        private void ReadHeader(ref Bsf bsf, BinaryReader reader)
        {
            var signature = reader.ReadBytes(4);
            if (!signature.SequenceEqual(BsfConstants.BsfHeaderSignature))
            {
                throw new InvalidDataException("Not valid BSF file");
            }

            var fileSize = reader.ReadVariableInt();
            if (fileSize != reader.BaseStream.Length)
            {
                throw new InvalidDataException("Truncated file");
            }

            bsf.Version = reader.ReadByte();
            bsf.PlatformType = (BsfPlatformType)reader.ReadByte();

            var modulesCount = reader.ReadVariableInt();
            bsf.Modules.AddRange(new BsfModule[modulesCount]);
        }

        #region Modules

        private void ReadModules(ref Bsf bsf, BinaryReader reader)
        {
            int moduleOffset = BsfConstants.BsfHeaderSize;
            int moduleSize = 0;

            for (var i = 0; i < bsf.Modules.Count; ++i)
            {
                reader.BaseStream.Seek(moduleOffset, SeekOrigin.Begin);

                bsf.Modules[i] = ReadModule(bsf, reader, out moduleSize);

                moduleOffset += moduleSize;
            }
        }

        private BsfModule ReadModule(Bsf bsf, BinaryReader reader, out int moduleSize)
        {
            var module = new BsfModule();

            var moduleOffset = (int)reader.BaseStream.Position;

            // Module size
            moduleSize = reader.ReadVariableInt();

            module.Target = (BsfModuleTargetType)reader.ReadByte();
            module.Architecture = (BsfModuleArchitecture)reader.ReadByte();

            // SEQ section size
            var seqLocation = reader.ReadVariableInt() + moduleOffset;
            module.SequencePoints.AddRange(new BsfSequencePoint[reader.ReadVariableInt()]);

            // SYMBOL section size
            var symLocation = reader.ReadVariableInt() + moduleOffset;
            module.Methods.AddRange(new BsfMethod[reader.ReadVariableInt()]);

            // FILE section size
            var fileLocation = reader.ReadVariableInt() + moduleOffset;

            // Clear is required to remove any predefined items
            module.Files.Clear();
            module.Files.AddRange(new string[reader.ReadVariableInt()]);

            module.Id = reader.ReadVariableString();
            module.Name = reader.ReadVariableString();


            reader.BaseStream.Seek(seqLocation, SeekOrigin.Begin);
            ReadSequencePoints(ref module, reader);

            reader.BaseStream.Seek(symLocation, SeekOrigin.Begin);
            ReadMethods(bsf, ref module, reader);

            reader.BaseStream.Seek(fileLocation, SeekOrigin.Begin);
            ReadFiles(ref module, reader);

            return module;
        }

        #endregion

        #region Files

        private void ReadFiles(ref BsfModule module, BinaryReader reader)
        {
            for (var i = 0; i < module.Files.Count; ++i)
            {
                module.Files[i] = reader.ReadVariableString();
            }
        }

        #endregion

        #region Methods

        private void ReadMethods(Bsf bsf, ref BsfModule module, BinaryReader reader)
        {
            for (var i = 0; i < module.Methods.Count; ++i)
            {
                if (bsf.PlatformType == BsfPlatformType.Xamarin)
                {
                    module.Methods[i] = ReadMethod(reader);
                }
                else
                {
                    module.Methods[i] = new BsfMethod() { Name = reader.ReadVariableString() };
                }
            }
        }

        private BsfMethod ReadMethod(BinaryReader reader)
        {
            var method = new BsfMethod();

            method.Token = reader.ReadVariableInt();
            method.Name = reader.ReadVariableString();

            return method;
        }

        #endregion

        #region Sequence points

        private void ReadSequencePoints(ref BsfModule module, BinaryReader reader)
        {
            for (var i = 0; i < module.SequencePoints.Count; ++i)
            {
                module.SequencePoints[i] = ReadSequencePoint(reader);
            }
        }

        private BsfSequencePoint ReadSequencePoint(BinaryReader reader)
        {
            var seqPoint = new BsfSequencePoint();

            seqPoint.Offset = reader.ReadVariableInt();
            seqPoint.MethodToken = reader.ReadVariableInt();
            seqPoint.FileIndex = reader.ReadVariableInt();

            if (seqPoint.FileIndex > 0)
            {
                seqPoint.LineNumber = reader.ReadVariableInt();
            }

            return seqPoint;
        }

        #endregion
    }
}
