using System;
using System.Runtime.InteropServices;

namespace BugseePlugin.iOS.Bindings
{
    internal class NativeImports
    {
        internal enum Signal
        {
            SIGILL = 4,     // Illegal Instruction
            SIGABRT = 6,    // Abort signal from 'abort'
            SIGFPE = 8,     // Floating-point exception
            SIGKILL = 9,    // Kill signal

            SIGBUS = 10,    // Bus error (bad memory access)
            SIGSEGV = 11    // Invalid memory reference
        }

        [DllImport("libc")]
        internal static extern int sigaction(Signal sig, IntPtr act, IntPtr oact);

        [DllImport("/usr/lib/libobjc.dylib", EntryPoint = "objc_msgSend")]
        internal extern static void void_objc_msgSend(IntPtr receiver, IntPtr selector);

        [DllImport("/usr/lib/libobjc.dylib", EntryPoint = "class_getInstanceMethod")]
        internal extern static IntPtr class_getInstanceMethod(IntPtr classHandle, IntPtr Selector);

        [DllImport("/usr/lib/libobjc.dylib", EntryPoint = "class_getClassMethod")]
        internal extern static IntPtr class_getClassMethod(IntPtr classHandle, IntPtr Selector);

        [DllImport("/usr/lib/libobjc.dylib", EntryPoint = "imp_implementationWithBlock")]
        internal extern static IntPtr imp_implementationWithBlock(ref ObjCRuntime.BlockLiteral block);

        [DllImport("/usr/lib/libobjc.dylib", EntryPoint = "method_setImplementation")]
        internal extern static void method_setImplementation(IntPtr method, IntPtr imp);


        [DllImport("/usr/lib/libobjc.dylib", EntryPoint = "method_getImplementation")]
        internal extern static Func<IntPtr, IntPtr, IntPtr, IntPtr> method_getImplementation_3(IntPtr method);

        [DllImport("/usr/lib/libobjc.dylib", EntryPoint = "method_getImplementation")]
        internal extern static Func<IntPtr, IntPtr, IntPtr> method_getImplementation_2(IntPtr method);

        [DllImport("/usr/lib/libobjc.dylib", EntryPoint = "method_getImplementation")]
        internal extern static Func<IntPtr, IntPtr> method_getImplementation_1(IntPtr method);

        [DllImport("/usr/lib/libobjc.dylib", EntryPoint = "method_getImplementation")]
        internal extern static Func<IntPtr> method_getImplementation_0(IntPtr method);

        [DllImport("/usr/lib/libobjc.dylib", EntryPoint = "method_getImplementation")]
        internal extern static IntPtr method_getImplementation(IntPtr method);

        [DllImport("/usr/lib/libobjc.dylib", EntryPoint = "method_getTypeEncoding")]
        internal extern static IntPtr method_getTypeEncoding(IntPtr method);

        [DllImport("/usr/lib/libobjc.dylib", EntryPoint = "method_getNumberOfArguments")]
        internal extern static nint method_getNumberOfArguments(IntPtr method);

        [DllImport("/usr/lib/libobjc.dylib", EntryPoint = "class_addMethod")]
        internal extern static IntPtr class_addMethod(IntPtr cls, IntPtr methodName, IntPtr imp, IntPtr types);

        [DllImport("/usr/lib/libobjc.dylib")]
        internal extern static IntPtr _Block_copy(IntPtr ptr);

        [DllImport("/usr/lib/libobjc.dylib")]
        internal extern static void _Block_release(IntPtr ptr);
    }
}
