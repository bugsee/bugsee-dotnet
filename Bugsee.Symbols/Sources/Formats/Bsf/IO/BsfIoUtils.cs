using System;

namespace BugseePlugin.Symbols.Formats.Bsf.IO
{
    internal sealed class BsfIoUtils
    {
        public static int MeasureVariableInt(int value)
        {
            bool first = true;

            var length = 0;

            while (first || value > 0)
            {
                first = false;

                ++length;

                value >>= 7;
            }

            return length;
        }

        public static int MeasureVarPrefixedDataLen(int dataLen)
        {
            // Get initial var_int size
            var initLen = MeasureVariableInt(dataLen);

            // Add data length
            var sumLen = dataLen + initLen;

            // Get new var_int size for size prefix and data
            var viLen = MeasureVariableInt(sumLen);

            // Get the final result: sum of var_int length and data length
            return viLen + dataLen;
        }
    }
}
