// Hand-written glue between the Bugsee iOS SDK (7.2.0) and the .NET binding.
//
// What lives here, and why it is native rather than managed:
//   - the BGSBugseeWrapper the SDK talks to (registered BEFORE launch, from this library's own
//     +load, so it does not depend on managed start-up; workbook 2.3)
//   - the launch helper (adds wrapper_info {type: DOTNET}, optional explicit crash signals)
//   - the main-thread hop for launch / stop / showReportDialog / deleteCollectedDataOnDevice
//
// The SDK's Bugsee.SPI contract is used from the .m file only. Managed code implements the small
// BGSNetWrapperDelegate protocol below and never sees BGSBugseeWrapper.
//
// Privacy (workbook 1.6): this library writes no log lines and builds no error text. Nothing from
// a native error or a user value is formatted anywhere in it.
#import <Foundation/Foundation.h>
#import <Bugsee/BugseeSPI.h>

NS_ASSUME_NONNULL_BEGIN

/// Implemented by managed code. Every method is optional; a missing one is answered natively
/// (requests get a nil reply, report hooks complete immediately).
@protocol BGSNetWrapperDelegate <NSObject>
@optional

/// A lifecycle event. `name` has the SDK's `com.bugsee.lifecycle.` prefix stripped once; a name
/// the glue does not know is forwarded all the same. Called on an SDK worker thread, one at a
/// time. Must not block and must not call back into Bugsee and wait for the result.
- (void)lifecycleEvent:(NSString *)name data:(nullable id)data;

/// A data request (the only type today is "vh"). Called on the main thread (the glue hops there
/// asynchronously when the SDK asks from another thread). `reply` may be called from any thread,
/// once; further calls are ignored. If it is never called (and the method does not throw) the glue
/// does not answer for you: the SDK bounds the request itself (500 ms, 50 ms for a wrapper that keeps
/// timing out) and ignores a later reply. Do NOT block the main thread waiting for the
/// managed runtime.
- (void)requestDataWithType:(NSString *)dataType reply:(void (^)(NSString *_Nullable data))reply;

/// Secure rectangles for `display`, as packed little-endian int32 [version, count, l,t,r,b, ...],
/// or nil for none (declared `id` so a managed delegate can also hand back a non-NSData keep-previous object without a cast). Called once per frame on the thread that snapshots it (currently main): keep
/// it cheap, never block. nil from the delegate (or no delegate) means "no rectangles" and clears the previous set. When the delegate throws or answers with a non-NSData object, the glue answers with a non-NSData object ([NSNull null]) so the SDK keeps the previous set; it never turns a failure into nil (that would unmask secure areas).
- (nullable id)secureRectanglesForDisplay:(NSInteger)display;

/// Report hooks. `completion` must be called; the glue guards it to run exactly once and also
/// completes natively when this method throws. When the process is terminating the hook is NOT
/// forwarded (workbook 8.1.1): the glue completes it.
- (void)beforeReportCreated:(id<BGSReportContract>)report completion:(BGSCallback)completion;
- (void)afterReportCreated:(id<BGSReportContract>)report completion:(BGSCallback)completion;

@end

@interface BGSNetBridge : NSObject

/// The compile-time identity (see BGSNetIdentity.h). Managed code compares its own copy to these.
@property(class, nonatomic, readonly) NSString *wrapperType;
@property(class, nonatomic, readonly) NSString *wrapperVersion;

/// Registers the wrapper with the SDK. Idempotent (dispatch_once). Already done by +load; the
/// launch helper calls it again, before launching, in case the linker dropped +load.
+ (void)ensureRegistered;

/// The managed delegate. Held strongly. Set it before launch.
+ (void)setDelegate:(nullable id<BGSNetWrapperDelegate>)delegate;

/// The newest channel the SDK delivered, or nil before registration finished. Always read through
/// this accessor, never cache the value (a re-registration mints a new channel). The channel
/// drops everything it receives while the SDK is not running. Submit with requiresFiltering = YES.
+ (nullable id<BGSWrapperChannel>)channel;

/// Refines the identity once the managed runtime is up. Keeps the same registered object (so no
/// new channel). `build` may be nil. Non-string context values are dropped, not stringified.
+ (void)refineIdentityWithBuild:(nullable NSString *)build context:(nullable NSDictionary<NSString *, id> *)context;

/// Launches the SDK. `options` is the caller's launch dictionary (copied, may be nil). The helper
/// sets wrapper_info = {type: DOTNET, version, build} itself (replacing any caller value) and puts
/// `crashSignals` under the capture.crash-signals option ONLY when it is non-nil: there is no
/// default mask here (open question, docs/README.md). Registers the wrapper first. Runs inline on
/// the main thread, asynchronously otherwise. `started` is called with the SDK's own result, on
/// whichever thread the SDK uses. A missing/empty token calls `started(NO)` without touching the SDK.
+ (void)launchWithToken:(NSString *)token
                options:(nullable NSDictionary<NSString *, id> *)options
           crashSignals:(nullable NSNumber *)crashSignals
                started:(nullable void (^)(BOOL success))started;

/// The dictionary the launch helper hands the SDK. Exposed so it can be inspected without a launch.
+ (NSDictionary<NSString *, id> *)launchOptionsFromOptions:(nullable NSDictionary<NSString *, id> *)options
                                               crashSignals:(nullable NSNumber *)crashSignals;

/// Relaunches the SDK with the same option assembly as launchWithToken:... (wrapper_info, explicit crash signals, caller options),
/// so a relaunch keeps the wrapper identity; the SDK joins a pending relaunch and a stop cancels it. Runs inline on main,
/// asynchronously otherwise. The SDK reuses the token of the last launch. `started` is the SDK's own result.
+ (void)relaunchWithOptions:(nullable NSDictionary<NSString *, id> *)options
               crashSignals:(nullable NSNumber *)crashSignals
                    started:(nullable void (^)(BOOL success))started;

+ (void)stop:(nullable void (^)(void))completion;

/// With a nil summary shows the plain dialog; otherwise the summary/description/severity/labels form.
+ (void)showReportDialogWithSummary:(nullable NSString *)summary
                        description:(nullable NSString *)description
                           severity:(BugseeSeverityLevel)severity
                             labels:(nullable NSArray<NSString *> *)labels;

+ (void)deleteCollectedDataIncludingIntermediate:(BOOL)includingIntermediate
                                includingBundles:(BOOL)includingBundles
                                      completion:(nullable void (^)(BOOL success))completion;

// ---- UIKit-touching public calls (facade group 2): inline on main, asynchronous hop otherwise (ordered with the other hops).
+ (void)captureViewHierarchy;
/// `view` is a UIView.
+ (void)addSecureView:(id)view;
+ (void)removeSecureView:(id)view;
+ (void)addSecureWebView:(nullable id)webView;

// ---- Appearance (BugseeTheme). A SYNCHRONOUS hop, because a set followed by a get must agree (workbook 5.6.2a): inline when
// already on main, otherwise queued to main and waited for, with a BOUNDED wait (mainSyncTimeoutSeconds) so a main thread that is
// itself waiting for the caller cannot deadlock it. NO / nil = rejected name or not finished in time (a queued set still lands).
// Only property names starting with "report" or "feedback" are accepted (native-surface.json "theme" lists them).
// `value` is a UIColor or an NSString per the property; nil resets to the SDK default. A read-only or unknown name returns NO / nil.
+ (BOOL)setAppearanceValue:(nullable id)value forName:(NSString *)name;
+ (nullable id)appearanceValueForName:(NSString *)name;

/// iOS 7.2.0 (bugsee-cocoa#135): live report handlers run on a serial background queue of the SDK, never on main, so main-ness no
/// longer tells a live report from a recovered one. This is `+[Bugsee reportHandlerCompletionAwaited]`: YES while the CALLING
/// thread is inside a handler call whose completion the SDK waits for (live), NO on the recovery path and on any other thread.
/// Read it synchronously inside the report hook, before returning. The binding is exactly 7.2.0, so the selector always exists.
+ (BOOL)reportHandlerCompletionAwaited;

/// The bound of the synchronous hop above, in seconds (default 2, clamped to 0.05 ... 10).
@property(class, nonatomic) NSTimeInterval mainSyncTimeoutSeconds;

@end

NS_ASSUME_NONNULL_END
