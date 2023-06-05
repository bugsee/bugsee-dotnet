using System;
using System.IO;
using System.Linq;

namespace BugseePlugin.Symbols.Formats.Mapping.IO
{
    internal static class WriterExtensions
    {
        private static byte[] GetFixedVariableInt(int value, int size)
        {
            int i, j;
            byte[] buf = new byte[10];
            ulong x = (ulong)value;

            for (i = 9; i > 0; i--)
            {
                if ((x & 127UL << i * 7) != 0) break;
            }

            if (size != 0 && ((i + 1) < size))
                i = size - 1;

            for (j = 0; j <= i; j++)
                buf[j] = (byte)(((x >> ((i - j) * 7)) & 127) | 128);

            buf[i] ^= 128;

            var rSize = i + 1;
            var result = new byte[rSize];

            Buffer.BlockCopy(buf, 0, result, 0, rSize);

            return result;
        }


        public static int ReadVariableInt(this BinaryReader reader)
        {
            ulong val = 0;
            byte b = 0;

            do
            {
                b = reader.ReadByte();
                val = (val << 7) | (ulong)(b & 127U);
            }
            while ((b & 128) != 0);

            return (int)val;
        }

        public static int ReadVariableIntInverse(this BinaryReader reader)
        {
            int val = 0;

            for (var i = 0; i < 4; ++i)
            {
                var b = reader.ReadByte();

                val |= (b & 0x7f) << (7 * i);

                if ((b & 0x80) == 0)
                {
                    return val;
                }
            }

            throw new Exception("Invalid variable int");
        }

        public static string ReadVariableString(this BinaryReader reader)
        {
            var len = reader.ReadVariableInt();

            byte[] bytes = new byte[len];
            reader.Read(bytes, 0, len);

            return System.Text.Encoding.UTF8.GetString(bytes);
        }

        public static int WriteVariableInt(this BinaryWriter writer, int value)
        {
            return writer.WriteVariableInt(value, 0);
        }
        public static int WriteVariableInt(this BinaryWriter writer, int value, int size)
        {
            var bytes = GetFixedVariableInt(value, size);

            writer.Write(bytes);

            return bytes.Length;
        }

        public static int WriteVariableString(this BinaryWriter writer, string value)
        {
            return writer.WriteVariableString(value, 0);
        }
        public static int WriteVariableString(this BinaryWriter writer, string value, int prefixSize)
        {
            var bytes = System.Text.Encoding.UTF8.GetBytes(value);
            var len = writer.WriteVariableInt(bytes.Length, prefixSize);
            writer.Write(bytes);

            return bytes.Length + len;
        }


        public static int ReadVariableZigZagInt(this BinaryReader reader)
        {
            int enc = ReadVariableIntInverse(reader);
            int val = enc >> 1;
            return ((enc & 1) == 0) ? val : -val;
        }
    }
}
