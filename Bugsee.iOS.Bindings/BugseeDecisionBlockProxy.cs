using System;
using System.Runtime.InteropServices;
using Foundation;
using ObjCRuntime;

namespace BugseePlugin.iOS.Bindings
{
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    internal delegate void ActionCallbackDelegate(IntPtr block, Bindings.BugseeLogEvent @event);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    internal delegate void ActionPtrCallbackDelegate(IntPtr block, IntPtr @event);

    [Preserve(Conditional = true)]
    internal class BugseeDecisionBlockProxy
    {
        IntPtr blockPtr;
        ActionCallbackDelegate invoker;

        [Preserve(Conditional = true)]
        public unsafe BugseeDecisionBlockProxy(BlockLiteral* block)
        {
            blockPtr = (IntPtr)block; // NativeImports._Block_copy((IntPtr)block);
            invoker = block->GetDelegateForBlock<ActionCallbackDelegate>();
        }

        // [Preserve(Conditional = true)]
        // ~BugseeDecisionBlockProxy()
        // {
        //     NativeImports._Block_release(blockPtr);
        // }

        [Preserve(Conditional = true)]
        public unsafe static Action<Bindings.BugseeLogEvent> Create(IntPtr block)
        {
            return new BugseeDecisionBlockProxy((BlockLiteral*)block).Invoke;
        }

        [Preserve(Conditional = true)]
        unsafe void Invoke(Bindings.BugseeLogEvent arg1)
        {
            invoker(blockPtr, arg1);
        }

        public unsafe static void InvokeWithLogEvent(IntPtr decisionBlock, IntPtr eventPtr)
        {
            BlockLiteral* block = (BlockLiteral*)decisionBlock;
            ActionPtrCallbackDelegate invoker = block->GetDelegateForBlock<ActionPtrCallbackDelegate>();
            if (invoker != null)
            {
                invoker.Invoke(decisionBlock, eventPtr);
            }
        }
    }
}
