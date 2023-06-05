using System;
using System.Drawing;
using System.Globalization;
using Foundation;

namespace BugseePlugin.Internals
{
    internal static partial class Extensions
    {
        public static DateTime NSDateToDateTime(this NSDate nsDate)
        {
            if (nsDate == null)
                return new DateTime();

            NSCalendar cal = NSCalendar.CurrentCalendar;
            int year = (int)cal.GetComponentFromDate(NSCalendarUnit.Year, nsDate);
            int month = (int)cal.GetComponentFromDate(NSCalendarUnit.Month, nsDate);
            int day = (int)cal.GetComponentFromDate(NSCalendarUnit.Day, nsDate);
            int hour = (int)cal.GetComponentFromDate(NSCalendarUnit.Hour, nsDate);
            int minute = (int)cal.GetComponentFromDate(NSCalendarUnit.Minute, nsDate);
            int second = (int)cal.GetComponentFromDate(NSCalendarUnit.Second, nsDate);
            int nanosecond = (int)cal.GetComponentFromDate(NSCalendarUnit.Nanosecond, nsDate);

            int millisecond = (nanosecond / 1000000);

            return new DateTime(year, month, day, hour, minute, second, millisecond, DateTimeKind.Local);
        }

        public static NSDate? DateTimeToNSDate(this DateTime dt)
        {
            if (dt == DateTime.MinValue)
                return null;

            DateTime ldt = dt.ToLocalTime();
            NSDateComponents components = new NSDateComponents();
            components.Year = ldt.Year;
            components.Month = ldt.Month;
            components.Day = ldt.Day;
            components.Hour = ldt.Hour;
            components.Minute = ldt.Minute;
            components.Second = ldt.Second;
            components.Nanosecond = (ldt.Millisecond * 1000000);

            return NSCalendar.CurrentCalendar.DateFromComponents(components);
        }

        private static bool HasSuperClass(NSObject? value, string? superClassName)
        {
            if (value != null)
            {
                if (value.Superclass != null)
                {
                    return value.Superclass.Name == superClassName;
                }
            }

            return false;
        }

        public static Object ToObject(this NSObject nsO)
        {
            return nsO.ToObject(typeof(object));
        }

        public static T ToObject<T>(this NSObject nsO)
        {
            return (T)nsO.ToObject(typeof(T));
        }

        public static Object ToObject(this NSObject nsO, Type targetType)
        {
            if (
                (nsO is NSString) || (nsO is NSMutableString) ||
                HasSuperClass(nsO, "NSString") || HasSuperClass(nsO, "NSMutableString")
            )
            {
                return nsO.ToString();
            }

            if ((nsO is NSDate) || HasSuperClass(nsO, "NSDate"))
            {
                var nsDate = (NSDate)nsO;
                return nsDate.NSDateToDateTime();
            }

            if ((nsO is NSDecimalNumber) || HasSuperClass(nsO, "NSDecimalNumber"))
            {
                return decimal.Parse(nsO.ToString(), CultureInfo.InvariantCulture);
            }

            if ((nsO is NSNumber) || HasSuperClass(nsO, "NSNumber"))
            {
                var x = new NSNumber(double.Parse(nsO.ToString(), CultureInfo.InvariantCulture));

                switch (Type.GetTypeCode(targetType))
                {
                    case TypeCode.Boolean:
                        return x.BoolValue;
                    case TypeCode.Char:
                        return Convert.ToChar(x.ByteValue);
                    case TypeCode.SByte:
                        return x.SByteValue;
                    case TypeCode.Byte:
                        return x.ByteValue;
                    case TypeCode.Int16:
                        return x.Int16Value;
                    case TypeCode.UInt16:
                        return x.UInt16Value;
                    case TypeCode.Int32:
                        return x.Int32Value;
                    case TypeCode.UInt32:
                        return x.UInt32Value;
                    case TypeCode.Int64:
                        return x.Int64Value;
                    case TypeCode.UInt64:
                        return x.UInt64Value;
                    case TypeCode.Single:
                        return x.FloatValue;
                    case TypeCode.Double:
                        return x.DoubleValue;
                }
            }

            if ((nsO is NSValue) || HasSuperClass(nsO, "NSValue"))
            {
                var v = (NSValue)nsO;

                if (targetType == typeof(IntPtr))
                {
                    return v.PointerValue;
                }

                if (targetType == typeof(SizeF))
                {
                    return v.SizeFValue;
                }

                if (targetType == typeof(RectangleF))
                {
                    return v.RectangleFValue;
                }

                if (targetType == typeof(PointF))
                {
                    return v.PointFValue;
                }
            }

            return nsO;
        }
    }
}
