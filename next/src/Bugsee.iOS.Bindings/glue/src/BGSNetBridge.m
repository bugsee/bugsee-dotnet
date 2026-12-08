// See BGSNetBridge.h. Compiled by scripts/build-glue.sh against the pinned Bugsee.xcframework.
#import "BGSNetBridge.h"

#import <stdatomic.h>

#import "BGSNetIdentity.h"

// Prefix the SDK puts on every lifecycle event name (BugseeSPI.h, BGSLifecycleEvent*). Verified
// against the SDK's own constants by the binding tests (native-surface.json "lifecycleEventPrefix").
static NSString *const kBGSNetLifecyclePrefix = @"com.bugsee.lifecycle.";

// `wrapper_info` launch option and its members. The SDK reads them in BugseeOptions.m
// (-updateLaunchOptions:) and BGSWrapperOptions.m. Not in any public header: extracted from the
// pinned source into native-surface.json "wrapperInfo", checked by the binding tests.
static NSString *const kBGSNetWrapperInfoKey = @"wrapper_info";
static NSString *const kBGSNetWrapperInfoTypeKey = @"type";
static NSString *const kBGSNetWrapperInfoVersionKey = @"version";
static NSString *const kBGSNetWrapperInfoBuildKey = @"build";

#pragma mark - Main-thread hop

// The ONLY way the glue reaches main (workbook 2.5.1): inline when already on main, otherwise an
// asynchronous dispatch. The glue never blocks a caller on the main queue: the SDK does that
// itself when it is launched off main, and a second wait from the bridge queue is how the
// reference wrapper deadlocked.
static void BGSNetRunOnMain(dispatch_block_t block) {
    if ([NSThread isMainThread]) {
        block();
    } else {
        dispatch_async(dispatch_get_main_queue(), block);
    }
}

// The ONE place the glue waits, and only for appearance (facade group 2): inline on main, otherwise queued to main and
// waited for with a finite bound, never forever. Returns NO when the block did not finish in time; it still runs later.
static _Atomic(double) gBGSNetMainSyncTimeout = 2.0;

static BOOL BGSNetRunOnMainBounded(dispatch_block_t block) {
    if ([NSThread isMainThread]) {
        block();
        return YES;
    }
    dispatch_semaphore_t finished = dispatch_semaphore_create(0);
    dispatch_async(dispatch_get_main_queue(), ^{
        block();
        dispatch_semaphore_signal(finished);
    });
    return dispatch_semaphore_wait(finished, dispatch_time(DISPATCH_TIME_NOW, (int64_t)(atomic_load(&gBGSNetMainSyncTimeout) * NSEC_PER_SEC))) == 0;
}

// Appearance is reached by property name; only the report and feedback properties of the SDK's theme are open to the facade.
static BOOL BGSNetThemeNameAllowed(NSString *name) {
    return [name isKindOfClass:[NSString class]] && ([name hasPrefix:@"report"] || [name hasPrefix:@"feedback"]);
}

#pragma mark - Call-once guard

@interface BGSNetOnce : NSObject {
@public
    _Atomic(int) _fired;
}
@end
@implementation BGSNetOnce
@end

// Returns YES for exactly the first caller.
static BOOL BGSNetClaim(BGSNetOnce *once) {
    return atomic_exchange(&once->_fired, 1) == 0;
}

static BGSCallback BGSNetOnceCallback(BGSCallback callback) {
    BGSNetOnce *once = [BGSNetOnce new];
    return ^{
        if (BGSNetClaim(once) && callback) {
            callback();
        }
    };
}

#pragma mark - The wrapper the SDK talks to

@interface BGSNetWrapper : NSObject <BugseeWrapper>
@property(atomic, strong, nullable) id<BGSWrapperChannel> channel;
@property(atomic, strong, nullable) id<BGSNetWrapperDelegate> delegate;
@property(atomic, copy, nullable) NSString *build;
@property(atomic, copy, nullable) NSDictionary<NSString *, NSString *> *contextValue;
@end

@implementation BGSNetWrapper

#pragma mark Identity (BGSBugseeWrapper required members)

- (NSString *)wrapperType {
    return BGS_NET_WRAPPER_TYPE;
}

- (NSString *)wrapperVersion {
    return BGS_NET_WRAPPER_VERSION;
}

- (NSString *)wrapperBuild {
    return self.build;
}

- (NSDictionary<NSString *, NSString *> *)context {
    return self.contextValue;
}

#pragma mark Channel

- (void)onWrapperChannelAvailable:(id<BGSWrapperChannel>)channel {
    // Store first, before anything else can throw (workbook 5.1.1). Flushing buffered data is the
    // caller's job, after setWrapper: returns.
    self.channel = channel;
}

#pragma mark Lifecycle

- (void)onLifecycleEvent:(NSString *)eventType data:(id)data {
    id<BGSNetWrapperDelegate> delegate = self.delegate;
    if (![delegate respondsToSelector:@selector(lifecycleEvent:data:)] || ![eventType isKindOfClass:[NSString class]]) {
        return;
    }
    // Strip the prefix once. A name without it, or one this glue has never heard of, goes through
    // unchanged: a newer SDK adding an event must still reach the subscriber (workbook 4.3).
    NSString *name = [eventType hasPrefix:kBGSNetLifecyclePrefix]
                         ? [eventType substringFromIndex:kBGSNetLifecyclePrefix.length]
                         : eventType;
    @try {
        [delegate lifecycleEvent:name data:data];
    } @catch (NSException *exception) {
        // Swallowed on purpose and not logged: the SDK captures our log output (workbook 1.6).
    }
}

#pragma mark Data requests

- (void)requestDataWithType:(NSString *)dataType callback:(id<BGSDataRequestResultCallback>)callback {
    BGSNetOnce *once = [BGSNetOnce new];
    void (^reply)(NSString *) = ^(NSString *data) {
        if (BGSNetClaim(once)) {
            [callback onResult:([data isKindOfClass:[NSString class]] ? data : nil)];
        }
    };
    id<BGSNetWrapperDelegate> delegate = self.delegate;
    if (![delegate respondsToSelector:@selector(requestDataWithType:reply:)]) {
        reply(nil);
        return;
    }
    // No glue-side timer, on purpose. The SDK bounds the request itself (500 ms, or 50 ms once a
    // wrapper timed out three times in a row) and counts a silent wrapper; answering nil for the
    // delegate would count as a real answer and defeat that degradation.
    // Delivered on the main thread, as the header promises: the only request ("vh") walks UIKit.
    BGSNetRunOnMain(^{
        @try {
            [delegate requestDataWithType:dataType reply:reply];
        } @catch (NSException *exception) {
            reply(nil);
        }
    });
}

#pragma mark Secure rectangles

- (NSData *)secureRectanglesForDisplay:(NSInteger)display {
    id<BGSNetWrapperDelegate> delegate = self.delegate;
    if (![delegate respondsToSelector:@selector(secureRectanglesForDisplay:)]) {
        return nil;
    }
    @try {
        id data = [delegate secureRectanglesForDisplay:display];
        // nil is a real "no rectangles" answer (clears). Anything else that is
        // not NSData must NOT come back as nil: the SDK keeps the previous set
        // only when it sees a non-NSData answer or an exception.
        if (data == nil || [data isKindOfClass:[NSData class]]) {
            return data;
        }
        return (NSData *)(id)[NSNull null];
    } @catch (NSException *exception) {
        // Keep-previous signal, never nil (nil would clear every secure rectangle).
        return (NSData *)(id)[NSNull null];
    }
}

#pragma mark Report handler

- (void)onBeforeReportCreated:(id<BGSReportContract>)report isTerminating:(BOOL)isTerminating completion:(BGSCallback)completion {
    [self forwardReport:report terminating:isTerminating completion:completion selector:@selector(beforeReportCreated:completion:)];
}

- (void)onAfterReportCreated:(id<BGSReportContract>)report isTerminating:(BOOL)isTerminating completion:(BGSCallback)completion {
    [self forwardReport:report terminating:isTerminating completion:completion selector:@selector(afterReportCreated:completion:)];
}

- (void)forwardReport:(id<BGSReportContract>)report
          terminating:(BOOL)terminating
           completion:(BGSCallback)completion
             selector:(SEL)selector {
    // Always completes, exactly once: the live path stalls the report until it does (workbook 8.1.2).
    BGSCallback done = BGSNetOnceCallback(completion);
    id<BGSNetWrapperDelegate> delegate = self.delegate;
    // A terminating process may have no managed runtime left to answer (workbook 8.1.1).
    if (terminating || ![delegate respondsToSelector:selector]) {
        done();
        return;
    }
    @try {
        if (selector == @selector(beforeReportCreated:completion:)) {
            [delegate beforeReportCreated:report completion:done];
        } else {
            [delegate afterReportCreated:report completion:done];
        }
    } @catch (NSException *exception) {
        done();
    }
}

@end

#pragma mark - Public bridge

static BGSNetWrapper *BGSNetSharedWrapper(void) {
    static BGSNetWrapper *wrapper;
    static dispatch_once_t once;
    dispatch_once(&once, ^{
        wrapper = [BGSNetWrapper new];
    });
    return wrapper;
}

@implementation BGSNetBridge

// Runs when the image is loaded, before managed code and before any launch. If the linker drops
// this class (no -force_load), +launchWithToken:... registers anyway.
+ (void)load {
    [self ensureRegistered];
}

+ (NSString *)wrapperType {
    return BGS_NET_WRAPPER_TYPE;
}

+ (NSString *)wrapperVersion {
    return BGS_NET_WRAPPER_VERSION;
}

+ (void)ensureRegistered {
    static dispatch_once_t once;
    dispatch_once(&once, ^{
        // Registration is a plain write with no launch dependency (ios-sync-report 3.2). The channel
        // arrives synchronously inside this call and is stored by onWrapperChannelAvailable:.
        [Bugsee setWrapper:BGSNetSharedWrapper()];
    });
}

+ (void)setDelegate:(id<BGSNetWrapperDelegate>)delegate {
    BGSNetSharedWrapper().delegate = delegate;
}

+ (id<BGSWrapperChannel>)channel {
    return BGSNetSharedWrapper().channel;
}

+ (void)refineIdentityWithBuild:(NSString *)build context:(NSDictionary<NSString *, id> *)context {
    BGSNetWrapper *wrapper = BGSNetSharedWrapper();
    wrapper.build = build;
    NSMutableDictionary<NSString *, NSString *> *strings = [NSMutableDictionary dictionary];
    [context enumerateKeysAndObjectsUsingBlock:^(id key, id value, BOOL *stop) {
        if ([key isKindOfClass:[NSString class]] && [value isKindOfClass:[NSString class]]) {
            strings[key] = value;  // workbook 3.2: drop non-string values, never stringify
        }
    }];
    wrapper.contextValue = strings.count > 0 ? [strings copy] : nil;
}

#pragma mark Launch

+ (NSDictionary<NSString *, id> *)launchOptionsFromOptions:(NSDictionary<NSString *, id> *)options
                                               crashSignals:(NSNumber *)crashSignals {
    NSMutableDictionary<NSString *, id> *result = options ? [options mutableCopy] : [NSMutableDictionary dictionary];
    // The SDK keys its .NET crash defaults off wrapper_info, not off setWrapper:.
    NSMutableDictionary<NSString *, id> *info = [NSMutableDictionary dictionary];
    info[kBGSNetWrapperInfoTypeKey] = BGS_NET_WRAPPER_INFO_TYPE;
    info[kBGSNetWrapperInfoVersionKey] = BGS_NET_WRAPPER_VERSION;
    NSString *build = BGSNetSharedWrapper().build;
    if (build.length > 0) {
        info[kBGSNetWrapperInfoBuildKey] = build;
    }
    result[kBGSNetWrapperInfoKey] = info;
    // No default mask is invented here. Absent -> the SDK's own default applies.
    if (crashSignals != nil) {
        result[BugseeOptionCaptureCrashSignals] = crashSignals;
    }
    return result;
}

+ (void)launchWithToken:(NSString *)token
                options:(NSDictionary<NSString *, id> *)options
           crashSignals:(NSNumber *)crashSignals
                started:(void (^)(BOOL))started {
    if (![token isKindOfClass:[NSString class]] || token.length == 0) {
        if (started) {
            started(NO);
        }
        return;
    }
    // Registration first, every time: the SDK reads the wrapper while launching and while
    // recovering a crash from the previous run (workbook 2.1, 2.3).
    [self ensureRegistered];

    NSString *tokenCopy = [token copy];
    NSDictionary<NSString *, id> *launchOptions = [self launchOptionsFromOptions:options crashSignals:crashSignals];
    BGSNetRunOnMain(^{
        [Bugsee launchWithToken:tokenCopy options:[BugseeOptions optionsFrom:launchOptions] started:started];
    });
}

+ (void)relaunchWithOptions:(NSDictionary<NSString *, id> *)options
               crashSignals:(NSNumber *)crashSignals
                    started:(void (^)(BOOL))started {
    // Registration first and the same option assembly as launch: a relaunch must keep wrapper_info (the SDK keys its
    // .NET crash handling off it) and the explicit crash signals.
    [self ensureRegistered];
    NSDictionary<NSString *, id> *launchOptions = [self launchOptionsFromOptions:options crashSignals:crashSignals];
    BGSNetRunOnMain(^{
        [Bugsee relaunchWithOptions:[BugseeOptions optionsFrom:launchOptions] started:started];
    });
}

#pragma mark Other calls that start the SDK or touch UIKit

+ (void)stop:(void (^)(void))completion {
    BGSNetRunOnMain(^{
        [Bugsee stop:completion];
    });
}

+ (void)showReportDialogWithSummary:(NSString *)summary
                        description:(NSString *)description
                           severity:(BugseeSeverityLevel)severity
                             labels:(NSArray<NSString *> *)labels {
    BGSNetRunOnMain(^{
        if (summary == nil) {
            [Bugsee showReportDialog];
        } else {
            [Bugsee showReportDialogWithSummary:summary description:(description ?: @"") severity:severity labels:labels];
        }
    });
}

+ (void)deleteCollectedDataIncludingIntermediate:(BOOL)includingIntermediate
                                includingBundles:(BOOL)includingBundles
                                      completion:(void (^)(BOOL))completion {
    BGSNetRunOnMain(^{
        [Bugsee deleteCollectedDataOnDevice:includingIntermediate includingBundles:includingBundles completion:completion];
    });
}

#pragma mark UIKit-touching public calls

+ (void)captureViewHierarchy {
    BGSNetRunOnMain(^{
        [Bugsee captureViewHierarchy];
    });
}

+ (void)addSecureView:(id)view {
    BGSNetRunOnMain(^{
        [Bugsee addSecureView:view];
    });
}

+ (void)removeSecureView:(id)view {
    BGSNetRunOnMain(^{
        [Bugsee removeSecureView:view];
    });
}

+ (void)addSecureWebView:(id)webView {
    BGSNetRunOnMain(^{
        [Bugsee addSecureWebView:webView];
    });
}

#pragma mark Appearance

+ (BOOL)reportHandlerCompletionAwaited {
    return Bugsee.reportHandlerCompletionAwaited;
}

+ (NSTimeInterval)mainSyncTimeoutSeconds {
    return atomic_load(&gBGSNetMainSyncTimeout);
}

+ (void)setMainSyncTimeoutSeconds:(NSTimeInterval)seconds {
    atomic_store(&gBGSNetMainSyncTimeout, MIN(MAX(seconds, 0.05), 10.0));
}

+ (BOOL)setAppearanceValue:(id)value forName:(NSString *)name {
    if (!BGSNetThemeNameAllowed(name)) {
        return NO;
    }
    NSString *key = [name copy];
    __block BOOL applied = NO;
    BOOL finished = BGSNetRunOnMainBounded(^{
        @try {
            id theme = [Bugsee getAppearance];
            NSString *setter = [NSString stringWithFormat:@"set%@%@:", [[key substringToIndex:1] uppercaseString], [key substringFromIndex:1]];
            // a read-only or unknown property has no setter: rejected, nothing is thrown
            if ([theme respondsToSelector:NSSelectorFromString(setter)]) {
                [theme setValue:value forKey:key];
                applied = YES;
            }
        } @catch (NSException *exception) {
            applied = NO;  // never logged and never formatted (workbook 1.6)
        }
    });
    return finished && applied;
}

+ (id)appearanceValueForName:(NSString *)name {
    if (!BGSNetThemeNameAllowed(name)) {
        return nil;
    }
    NSString *key = [name copy];
    __block id result = nil;
    BOOL finished = BGSNetRunOnMainBounded(^{
        @try {
            id theme = [Bugsee getAppearance];
            if ([theme respondsToSelector:NSSelectorFromString(key)]) {
                result = [theme valueForKey:key];
            }
        } @catch (NSException *exception) {
            result = nil;
        }
    });
    return finished ? result : nil;
}

@end
