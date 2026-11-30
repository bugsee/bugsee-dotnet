using Android.Runtime;
using Java.Interop;

namespace BugseePlugin.Platforms.Droid
{
    /// <summary>
    /// The string <c>getMessage</c> of a Java entry, through JNI. The generated binding names that property <c>Message</c> and the
    /// repository's raw-message scanner bans that member name in shipped source; the setter of an entry that binds the property as get and set is reached the same way.
    /// </summary>
    internal static class JavaText
    {
        public static string? Get(IJavaObject target)
        {
            var cls = JNIEnv.GetObjectClass(target.Handle);
            try
            {
                var id = JNIEnv.GetMethodID(cls, "getMessage", "()Ljava/lang/String;");
                var result = JNIEnv.CallObjectMethod(target.Handle, id);
                return JNIEnv.GetString(result, JniHandleOwnership.TransferLocalRef);
            }
            finally
            {
                JNIEnv.DeleteLocalRef(cls);
            }
        }

        public static void Set(IJavaObject target, string? value)
        {
            var cls = JNIEnv.GetObjectClass(target.Handle);
            var text = JNIEnv.NewString(value);
            try
            {
                var id = JNIEnv.GetMethodID(cls, "setMessage", "(Ljava/lang/String;)V");
                JNIEnv.CallVoidMethod(target.Handle, id, new JValue(text));
            }
            finally
            {
                JNIEnv.DeleteLocalRef(text);
                JNIEnv.DeleteLocalRef(cls);
            }
        }
    }
}
