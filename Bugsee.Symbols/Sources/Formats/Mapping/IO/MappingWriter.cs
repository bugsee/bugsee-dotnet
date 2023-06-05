using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;

namespace BugseePlugin.Symbols.Formats.Mapping.IO
{
    internal sealed class MappingWriter : IDebugSymbolsFormatWriter
    {
        private readonly object writeLock = new object();

        internal enum MappingOutputMode : byte
        {
            Text = 1,
            Binary = 2
        }

        internal MappingWriter(MappingOutputMode mode)
        {
            Mode = mode;
        }

        private MappingOutputMode Mode { get; set; }

        public void Write(string fileName, IDebugSymbolsFormatEntry debugData)
        {
            if (debugData is Mapping mapping)
            {
                this.Write(fileName, mapping);
            }
            else
            {
                throw new InvalidDataException("debugData is not Mapping instance");
            }
        }

        public void Write(string filePath, Mapping mapping)
        {
            if (mapping == null)
            {
                throw new ArgumentException("Mapping must not be null");
            }

            using (var stream = new FileStream(filePath, FileMode.Create, FileAccess.ReadWrite))
            {
                Write(stream, mapping, true);
            }
        }

        public void Write(Stream stream, Mapping mapping, bool leaveOpen = true)
        {
            if (mapping == null)
            {
                throw new ArgumentException("BSF must not be null");
            }

            lock (writeLock)
            {
                switch (Mode)
                {
                    case MappingOutputMode.Text:
                        WriteTextual(stream, mapping, leaveOpen);
                        break;

                    case MappingOutputMode.Binary:
                        WriteBinary(stream, mapping, leaveOpen);
                        break;

                    default:
                        break;
                }
            }
        }

        #region Textual ouput

        private void WriteTextual(Stream stream, Mapping mapping, bool leaveOpen)
        {
            using (var writer = new StreamWriter(stream, System.Text.Encoding.UTF8))
            {
                WriteHeaderText(writer, mapping);
                WriteFilesText(writer, mapping.Files);
                WriteMethodsText(writer, mapping.Methods.Values);
            }
        }

        private void WriteHeaderText(StreamWriter writer, Mapping mapping)
        {
            writer.WriteLine($"# Generator: Bugsee .NET symbols collector");
            writer.WriteLine($"# Version: {mapping.Version}");
            writer.WriteLine($"# ModuleId: {mapping.ModuleId}");
            writer.WriteLine($"# ModuleName: {mapping.ModuleName}");
            writer.WriteLine($"# ModuleVersion: {mapping.ModuleVersion}");
            writer.Flush();
        }

        private void WriteMethodsText(StreamWriter writer, IEnumerable<MappingMethod> methods)
        {
            writer.WriteLine("METHODS:");

            foreach (var method in methods)
            {
                foreach (var signature in method.Signatures)
                {
                    writer.WriteLine(signature);
                }

                foreach (var sequencePoint in method.ManagedSequencePoints)
                {
                    writer.WriteLine($"{sequencePoint.Offset}:{sequencePoint.LineNumber}:{sequencePoint.FileIndex}");
                }

                writer.WriteLine("-");

                foreach (var sequencePoint in method.NativeSequencePoints)
                {
                    writer.WriteLine($"{sequencePoint.NativeOffset}:{sequencePoint.ILOffset}");
                }
            }

            writer.Flush();
        }

        private void WriteFilesText(StreamWriter writer, IEnumerable<string> files)
        {
            writer.WriteLine("FILES:");

            foreach (var file in files)
            {
                writer.WriteLine(file);
            }

            writer.Flush();
        }

        #endregion

        #region Binary output

        private void WriteBinary(Stream stream, Mapping mapping, bool leaveOpen)
        {
            using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen))
            {
                WriteHeaderBinary(writer, mapping);
                WriteFilesBinary(writer, mapping);
                WriteMethodsBinary(writer, mapping);

                writer.Flush();
            }
        }

        private void WriteHeaderBinary(BinaryWriter writer, Mapping mapping)
        {
            writer.Write(MappingContants.MappingHeaderSignature);
            writer.Write((byte)mapping.Version);
            writer.WriteVariableString(mapping.ModuleArch);
            writer.WriteVariableString(mapping.ModuleId);
            writer.WriteVariableString(mapping.ModuleName);
            writer.WriteVariableString(mapping.ModuleVersion);
            CreateStringItemsSection(writer, mapping.ModuleSignatures);
        }

        private void WriteFilesBinary(BinaryWriter writer, Mapping mapping)
        {
            // Files count prefix
            CreateStringItemsSection(writer, mapping.Files);
        }

        private void WriteMethodsBinary(BinaryWriter writer, Mapping mapping)
        {
            // Methods count prefix
            writer.WriteVariableInt(mapping.Methods.Count);

            foreach (var methodEntry in mapping.Methods)
            {
                var method = methodEntry.Value;

                // Write signatures
                writer.WriteVariableInt(method.Signatures.Count);
                foreach (var signature in method.Signatures)
                {
                    writer.WriteVariableString(signature);
                }

                // Write managed sequence points
                writer.WriteVariableInt(method.ManagedSequencePoints.Count);
                foreach (var managedSP in method.ManagedSequencePoints)
                {
                    writer.WriteVariableInt(managedSP.Offset);
                    writer.WriteVariableInt(managedSP.LineNumber);
                    writer.WriteVariableInt(managedSP.FileIndex);
                }

                // Write native sequence points
                writer.WriteVariableInt(method.NativeSequencePoints.Count);
                foreach (var nativeSP in method.NativeSequencePoints)
                {
                    writer.WriteVariableInt(nativeSP.NativeOffset);
                    writer.WriteVariableInt(nativeSP.ILOffset);
                }
            }
        }

        #endregion

        private void CreateStringItemsSection(BinaryWriter writer, IEnumerable<string> items)
        {
            if (items != null)
            {
                // Files count prefix
                writer.WriteVariableInt(items.Count());

                // Write files (FILE section)
                foreach (var item in items)
                {
                    writer.WriteVariableString(item);
                }
            }
            else
            {
                writer.WriteVariableInt(0);
            }
        }
    }
}
