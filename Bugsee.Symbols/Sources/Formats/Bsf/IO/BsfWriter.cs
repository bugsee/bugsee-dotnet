using System;
using System.Collections.Generic;
using System.IO;

namespace BugseePlugin.Symbols.Formats.Bsf.IO
{
    internal sealed class BsfWriter : IDebugSymbolsFormatWriter
    {
        private object writeLock = new object();

        public void Write(string fileName, IDebugSymbolsFormatEntry debugData)
        {
            if (debugData is Bsf bsf)
            {
                Write(fileName, bsf);
            }
            else
            {
                throw new InvalidDataException("debugData is not Bsf instance");
            }
        }

        public void Write(string filePath, Bsf bsf)
        {
            if (bsf == null)
            {
                throw new ArgumentException("BSF must not be null");
            }

            using (var stream = new FileStream(filePath, FileMode.Create, FileAccess.ReadWrite))
            {
                Write(stream, bsf, true);
            }
        }

        public void Write(Stream stream, Bsf bsf, bool leaveOpen = true)
        {
            if (bsf == null)
            {
                throw new ArgumentException("BSF must not be null");
            }

            lock (writeLock)
            {
                using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen))
                {
                    writer.Seek(0, SeekOrigin.Begin);

                    WriteHeader(bsf, writer);
                    WriteBody(bsf, writer);

                    writer.Seek(4, SeekOrigin.Begin);
                    writer.WriteVariableInt((int)writer.BaseStream.Length, 4);

                    writer.Flush();
                }
            }
        }


        private void WriteHeader(Bsf bsf, BinaryWriter writer)
        {
            // Signature
            writer.Write(BsfConstants.BsfHeaderSignature);

            // Total file size
            writer.WriteVariableInt(0, 4);

            // Version
            writer.Write(bsf.Version);

            // PlatormType
            writer.Write((byte)bsf.PlatformType);

            // Modules count
            writer.WriteVariableInt(bsf.Modules.Count, 4);

            writer.Flush();
        }

        private void WriteBody(Bsf bsf, BinaryWriter writer)
        {
            foreach (var module in bsf.Modules)
            {
                WriteModule(bsf, module, writer);
            }
        }

        private void WriteModule(Bsf bsf, BsfModule module, BinaryWriter writer)
        {
            var moduleOffset = (int)writer.BaseStream.Position;

            // Space for module size
            writer.WriteVariableInt(0, 4);

            // Module target
            writer.Write((byte)module.Target);

            // Module architecture
            writer.Write((byte)module.Architecture);

            // Sequence points location and count
            writer.WriteVariableInt(0, 4);
            writer.WriteVariableInt(module.SequencePoints.Count, 4);

            // Methods entries location and count
            writer.WriteVariableInt(0, 4);
            writer.WriteVariableInt(module.Methods.Count, 4);

            // Files entries location and count
            writer.WriteVariableInt(0, 4);
            writer.WriteVariableInt(module.Files.Count, 4);

            // Module UUID/MVID
            writer.WriteVariableString(module.Id, 1);

            // Module name
            writer.WriteVariableString(module.Name, 2);


            // SEQ
            var seqLocation = (int)writer.BaseStream.Position - moduleOffset;
            foreach (var sp in module.SequencePoints)
            {
                WriteSequencePoint(sp, writer);
            }

            // SYMBOL
            var methodsLocation = (int)writer.BaseStream.Position - moduleOffset;
            foreach (var method in module.Methods)
            {
                if (bsf.PlatformType == BsfPlatformType.Xamarin)
                {
                    // Only Xamarin requires additional 'Token' field
                    writer.WriteVariableInt(method.Token, 0);
                }

                writer.WriteVariableString(method.Name);
            }

            // FILE
            var filesLocation = (int)writer.BaseStream.Position - moduleOffset;
            CreateStringItemsSection(writer, module.Files);


            var moduleSize = ((int)writer.BaseStream.Position - moduleOffset);

            // Set poisitions
            writer.Seek(moduleOffset, SeekOrigin.Begin);
            writer.WriteVariableInt(moduleSize, 4);

            // SEQ location
            writer.Seek(2, SeekOrigin.Current);
            writer.WriteVariableInt(seqLocation, 4);

            // SYMBOL location
            writer.Seek(4, SeekOrigin.Current);
            writer.WriteVariableInt(methodsLocation, 4);

            // FILE location
            writer.Seek(4, SeekOrigin.Current);
            writer.WriteVariableInt(filesLocation, 4);

            // Seek to end of module
            writer.Seek(moduleOffset + moduleSize, SeekOrigin.Begin);

            writer.Flush();
        }

        private void WriteSequencePoint(BsfSequencePoint seqPoint, BinaryWriter writer)
        {
            // Offset
            writer.WriteVariableInt(seqPoint.Offset);

            // Method (Symbol) token
            writer.WriteVariableInt(seqPoint.MethodToken);

            // File
            writer.WriteVariableInt(seqPoint.FileIndex);

            // Dump line number only if we have file reference
            if (seqPoint.FileIndex > 0)
            {
                // Line number
                writer.WriteVariableInt(seqPoint.LineNumber);
            }
        }

        private void CreateStringItemsSection(BinaryWriter writer, IEnumerable<string> items)
        {
            // Write files (FILE section)
            foreach (var item in items)
            {
                writer.WriteVariableString(item);
            }
        }

        private byte[] CaptureAndMeasureBytes(Action<BinaryWriter> action)
        {
            using (var stream = new MemoryStream(0))
            using (var memWriter = new BinaryWriter(stream))
            {
                action(memWriter);

                return stream.ToArray();
            }
        }
    }
}
