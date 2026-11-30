using System;
using System.Runtime.CompilerServices;
using Bugsee.Internal.Adapters.Ios;
using Bugsee.iOS.Bindings;
using Foundation;
using ObjCRuntime;

namespace Bugsee.Platforms.Ios
{
    /// <summary>
    /// The managed <c>BGSNetWrapperDelegate</c> the glue calls. Thin: converts and forwards to <see cref="IIosWrapperCallbacks"/>.
    /// No exception leaves a callback. Threads are the SDK's: lifecycle on a worker queue, data requests and (currently)
    /// secure rectangles on main, report hooks on main (live) or off main (recovered).
    /// </summary>
    [Register("BugseeNetManagedWrapperDelegate")]
    internal sealed class IosWrapperDelegate : BGSNetWrapperDelegate
    {
        private readonly IIosWrapperCallbacks _callbacks;

        public IosWrapperDelegate(IIosWrapperCallbacks callbacks)
        {
            _callbacks = callbacks ?? throw new ArgumentNullException(nameof(callbacks));
        }

        public override void LifecycleEvent(string name, NSObject? data)
        {
            try
            {
                object? payload = data is NSString text ? (string)text : data;
                _callbacks.OnLifecycleEvent(name, payload);
            }
            catch (Exception)
            {
                // never unwinds into the SDK; nothing is logged (the SDK captures our output)
            }
        }

        public override void RequestData(string dataType, BGSNetDataReplyHandler reply)
        {
            try
            {
                _callbacks.OnRequestData(dataType, answer => reply(answer));
            }
            catch (Exception)
            {
                try { reply(null); } catch (Exception) { }
            }
        }

        public override NSData SecureRectangles(nint display)
        {
            try
            {
                var answer = _callbacks.OnSecureRectangles((int)display);
                if (answer.Kind == SecureRectanglesAnswerKind.Data && answer.Bytes != null)
                {
                    return NSData.FromArray(answer.Bytes);
                }
            }
            catch (Exception)
            {
                // fall through to keep-previous
            }
            return KeepPrevious();
        }

        /// <summary>
        /// The glue's "keep the previous set" signal is a NON-NSData object ([NSNull null]); nil would CLEAR every secure
        /// area. The binding declares the return type as NSData, so the NSNull instance is handed back as one without a
        /// cast the runtime would refuse (its handle is what the trampoline returns). UNVERIFIED on a device; the clean fix
        /// is a binding change to <c>NSObject</c> (see the report, sharedFileRequests). Backstop: if the runtime ever refuses the
        /// punned return, the exception reaches the glue's @catch, which also answers [NSNull null] (BGSNetBridge.m), so the path stays fail-closed.
        /// </summary>
        private static NSData KeepPrevious() => Unsafe.As<NSData>(NSNull.Null);

        public override void BeforeReportCreated(BGSReportContract report, BGSNetReportDoneHandler completion)
        {
            try
            {
                _callbacks.OnBeforeReportCreated(new BindingReportNative(report), () => completion());
            }
            catch (Exception)
            {
                try { completion(); } catch (Exception) { }
            }
        }

        public override void AfterReportCreated(BGSReportContract report, BGSNetReportDoneHandler completion)
        {
            try
            {
                _callbacks.OnAfterReportCreated(new BindingReportNative(report), () => completion());
            }
            catch (Exception)
            {
                try { completion(); } catch (Exception) { }
            }
        }
    }
}
