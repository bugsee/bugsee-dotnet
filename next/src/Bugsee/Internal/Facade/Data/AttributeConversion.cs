using System;
using System.Globalization;

namespace BugseePlugin.Internal.Facade.Data
{
    /// <summary>
    /// <c>GetAttribute&lt;T&gt;</c> conversion: the stored value as is when it already is a <c>T</c>,
    /// otherwise a numeric or boolean conversion that must be exact (no truncation, no overflow). Anything else is a "no".
    /// </summary>
    internal static class AttributeConversion
    {
        public static bool TryConvert<T>(object value, out T? result)
        {
            result = default;
            var target = Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T);
            if (value is T same)
            {
                result = same;
                return true;
            }

            if (!IsNumber(value) || !(IsNumber(target) || target == typeof(decimal)))
            {
                return false;
            }

            try
            {
                var converted = Convert.ChangeType(value, target, CultureInfo.InvariantCulture)!;
                // an exact conversion converts back to the same number (rejects 2.5 -> 2 and 1.1f widening artefacts only when lossy)
                var back = Convert.ChangeType(converted, value.GetType(), CultureInfo.InvariantCulture);
                if (!back!.Equals(value))
                {
                    return false;
                }
                result = (T)converted;
                return true;
            }
            catch (Exception ex) when (ex is OverflowException || ex is InvalidCastException || ex is FormatException)
            {
                return false;
            }
        }

        private static bool IsNumber(object value) => IsNumber(value.GetType());

        private static bool IsNumber(Type type) =>
            Type.GetTypeCode(type) is TypeCode.SByte or TypeCode.Byte or TypeCode.Int16 or TypeCode.UInt16 or TypeCode.Int32
                or TypeCode.UInt32 or TypeCode.Int64 or TypeCode.UInt64 or TypeCode.Single or TypeCode.Double or TypeCode.Decimal;
    }
}
