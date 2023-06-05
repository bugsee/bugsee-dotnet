using System;
using System.Runtime.InteropServices;
using Foundation;
using ObjCRuntime;

namespace BugseePlugin.iOS.Bindings
{
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    internal delegate void ActionCallbackDelegate(IntPtr block, IntPtr @event);

    [Preserve(Conditional = true)]
    internal class BugseeDecisionBlockProxy
    {
        IntPtr blockPtr;
        ActionCallbackDelegate invoker;

        [Preserve(Conditional = true)]
        public unsafe BugseeDecisionBlockProxy(BlockLiteral* block)
        {
            blockPtr = NativeImports._Block_copy((IntPtr)block);
            invoker = block->GetDelegateForBlock<ActionCallbackDelegate>();
        }

        [Preserve(Conditional = true)]
        ~BugseeDecisionBlockProxy()
        {
            NativeImports._Block_release(blockPtr);
        }

        [Preserve(Conditional = true)]
        public unsafe static Action<IntPtr> Create(IntPtr block)
        {
            return new BugseeDecisionBlockProxy((BlockLiteral*)block).Invoke;
        }

        [Preserve(Conditional = true)]
        unsafe void Invoke(IntPtr arg1)
        {
            invoker(blockPtr, arg1);
        }
    }
}
