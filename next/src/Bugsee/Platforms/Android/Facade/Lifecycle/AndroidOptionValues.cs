using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Facade.Lifecycle;
using Com.Bugsee.Library.Contracts.Common;
using Com.Bugsee.Library.Contracts.Options;
using Java.Interop;

namespace BugseePlugin.Platforms.Droid
{
    /// <summary>Conversions between the typed option records and the Java values the SDK reads. No decisions: the typing is in the converter.</summary>
    internal static class AndroidOptionValues
    {
        private const string FrameRateClass = "com.bugsee.library.contracts.options.FrameRate";
        private const string VideoQualityClass = "com.bugsee.library.contracts.options.VideoQuality";
        private const string NdkClass = "com.bugsee.library.BugseeNdk";

        public static IDictionary<string, Java.IO.ISerializable> ToJavaMap(IReadOnlyList<AndroidNativeOption> options)
        {
            return AndroidOptionMap.Build(options, ToJava);
        }

        public static bool NdkClassExists()
        {
            try { return AppClass(NdkClass) != null; }
            catch (Java.Lang.ClassNotFoundException) { return false; }
        }

        public static IReadOnlyDictionary<string, object?>? ToManagedMap(IDictionary<string, Java.IO.ISerializable>? native)
        {
            if (native == null) return null;
            var map = new Dictionary<string, object?>(native.Count, StringComparer.Ordinal);
            foreach (var pair in native)
            {
                map[pair.Key] = ToManaged(pair.Value);
            }
            return map;
        }

        private static Java.IO.ISerializable? ToJava(AndroidNativeOption option)
        {
            switch (option.Kind)
            {
                case AndroidOptionValueKind.Bool: return Java.Lang.Boolean.ValueOf((bool)option.Value);
                case AndroidOptionValueKind.Int: return Java.Lang.Integer.ValueOf((int)option.Value);
                case AndroidOptionValueKind.Float: return Java.Lang.Float.ValueOf((float)option.Value);
                case AndroidOptionValueKind.String: return new Java.Lang.String(((string)option.Value).ToCharArray());
                case AndroidOptionValueKind.Enum: return ToJavaEnum(option.EnumKind, (int)option.Value);
                default: return null;
            }
        }

        // FrameRate and VideoQuality are not in the trimmed binding (a request to P1 is open), so they are built by Java reflection.
        private static Java.IO.ISerializable? ToJavaEnum(NativeEnumKind? kind, int value)
        {
            switch (kind)
            {
                case NativeEnumKind.IssueSeverity: return IssueSeverity.FromIntValue(value);
                case NativeEnumKind.LogLevel: return LogLevel.FromRawValue((sbyte)value);
                case NativeEnumKind.FrameRate: return FromIntValue(FrameRateClass, value);
                case NativeEnumKind.VideoQuality: return FromIntValue(VideoQualityClass, value);
                default: return null;
            }
        }

        // The one-argument Class.forName uses the class loader of the calling Java frame; a thread with none (a .NET threadpool
        // thread after ConfigureAwait(false)) falls back to the boot loader and never finds com.bugsee.*. Use the app loader.
        private static Java.Lang.Class? AppClass(string name)
            => Java.Lang.Class.ForName(name, false, Android.App.Application.Context.ClassLoader);

        private static Java.IO.ISerializable? FromIntValue(string className, int value)
        {
            var method = AppClass(className)?.GetMethod("fromIntValue", Java.Lang.Integer.Type!);
            return method?.Invoke(null, Java.Lang.Integer.ValueOf(value))?.JavaCast<Java.IO.ISerializable>();
        }

        private static object? ToManaged(Java.IO.ISerializable? value)
        {
            switch (value)
            {
                case Java.Lang.Boolean b: return b.BooleanValue();
                case Java.Lang.Integer i: return i.IntValue();
                case Java.Lang.Long l: return l.LongValue();
                case Java.Lang.Float f: return f.FloatValue();
                case Java.Lang.Double d: return d.DoubleValue();
                case Java.Lang.String s: return s.ToString();
                case Java.Lang.Enum e: return e.Name();
                default: return null;
            }
        }
    }

    /// <summary>The SDK's <c>Callback1&lt;Boolean&gt;</c> over a managed action.</summary>
    internal sealed class AndroidBoolCallback : Java.Lang.Object, ICallback1
    {
        private readonly Action<bool> _callback;

        public AndroidBoolCallback(Action<bool> callback) => _callback = callback;

        public void Run(Java.Lang.Object? value) => _callback(value is Java.Lang.Boolean b && b.BooleanValue());
    }
}
