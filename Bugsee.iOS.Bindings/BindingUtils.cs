using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.InteropServices;
// using System.Linq;
using Foundation;
using static BugseePlugin.iOS.Bindings.NativeImports;

namespace BugseePlugin.iOS.Bindings
{
    internal static class Utils
    {
        private static Type? runtime;


        internal static NSDictionary? ToNSDictionary<K, V>(IDictionary<K, V>? dict)
        {
            if (dict != null)
            {
                var keys = new NSObject[dict.Count];
                var values = new NSObject?[dict.Count];

                var i = 0;
                foreach (KeyValuePair<K, V> pair in dict)
                {
                    keys[i] = NSObject.FromObject(pair.Key);

                    if (pair.Value is IDictionary<string, object> dictValue)
                    {
                        values[i] = ToNSDictionary<string, object>(dictValue);
                    }
                    else
                    {
                        values[i] = NSObject.FromObject(pair.Value);
                    }

                    ++i;
                }

                return NSDictionary.FromObjectsAndKeys(values, keys);
            }

            return null;
        }

        internal static NSException ToNsException(object e)
        {
            var ex = e as Exception;

            if (ex != null)
            {
                var serializedException = Bugsee.SerializeException(ex);

                return new NSException("DotnetManagedException", serializedException, null);
            }
            else
            {
                Console.WriteLine("Not valid exception!");
            }

            var name = "Managed .NET Exception";
            var reason = e?.ToString()?.Replace("%", "%%") ?? "";

            return new NSException(name, reason, null);
        }

        internal static void InterruptSignals(Action interrupt, params Signal[] signals)
        {
            var signalHandles = new IntPtr[signals.Length];

            for (var i = 0; i < signalHandles.Length; ++i)
            {
                var hSignal = Marshal.AllocHGlobal(512);
                NativeImports.sigaction(signals[i], IntPtr.Zero, hSignal);
                signalHandles[i] = hSignal;
            }

            // Call our code back. Let it make its own magic
            interrupt();

            // Restore
            for (var i = 0; i < signalHandles.Length; ++i)
            {
                var hSignal = signalHandles[i];
                NativeImports.sigaction(signals[i], hSignal, IntPtr.Zero);
                Marshal.FreeHGlobal(hSignal);
            }
        }

        internal static MethodInfo? GetPlatformMethod(string methodName, BindingFlags bFlags)
        {
            if (runtime == null)
            {
                runtime = Type.GetType("Mono.Runtime");
            }

            return runtime?.GetMethod(methodName, bFlags);
        }
    }
}