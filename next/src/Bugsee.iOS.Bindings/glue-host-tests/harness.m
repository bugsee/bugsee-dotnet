// Host harness for glue/src/BGSNetBridge.m against a STUB of the SDK (stub/Bugsee/BugseeSPI.h).
// Run with scripts/test-glue-host.sh. Evidence about the glue's own logic only, not about the real SDK or a device.
#import <Foundation/Foundation.h>
#import <Bugsee/BugseeSPI.h>
#import "BGSNetBridge.h"

static int gFailures = 0;
#define CHECK(cond, ...) do { if (!(cond)) { gFailures++; printf("FAIL line %d: %s -- ", __LINE__, #cond); printf(__VA_ARGS__); printf("\n"); } } while (0)

// ---------------------------------------------------------------- stub SDK
NSString *const BugseeOptionCaptureCrashSignals = @"com.bugsee.option.capture.crash-signals";
@implementation BugseeOptions
+ (BugseeOptions *)optionsFrom:(NSDictionary *)options { BugseeOptions *o = [BugseeOptions new]; o.dictionary = options; return o; }
@end

static int gSetWrapperCalls = 0;
static id<BugseeWrapper> gWrapper;
static NSMutableArray<NSString *> *gSdkCalls;
static NSDictionary *gLaunchOptions;
static BOOL gLaunchOnMain;
static int gSetWrapperCallsAtLaunch = -1;
static NSObject<BGSWrapperChannel> *gFakeChannel;

@interface FakeChannel : NSObject <BGSWrapperChannel> @end
@implementation FakeChannel @end

@implementation Bugsee
+ (void)setWrapper:(id<BugseeWrapper>)wrapper {
    gSetWrapperCalls++;
    gWrapper = wrapper;
    gFakeChannel = [FakeChannel new];
    [wrapper onWrapperChannelAvailable:gFakeChannel];  // synchronous, like the SDK
}
+ (Bugsee *)launchWithToken:(NSString *)t options:(BugseeOptions *)o started:(void (^)(BOOL))started {
    [gSdkCalls addObject:@"launch"];
    gLaunchOptions = o.dictionary;
    gLaunchOnMain = [NSThread isMainThread];
    gSetWrapperCallsAtLaunch = gSetWrapperCalls;
    if (started) started(YES);
    return nil;
}
+ (void)stop:(void (^)(void))c { [gSdkCalls addObject:[NSThread isMainThread] ? @"stop-main" : @"stop-bg"]; if (c) c(); }
+ (void)showReportDialog { [gSdkCalls addObject:[NSThread isMainThread] ? @"dialog-main" : @"dialog-bg"]; }
+ (void)showReportDialogWithSummary:(NSString *)s description:(NSString *)d severity:(BugseeSeverityLevel)l labels:(NSArray *)labels {
    [gSdkCalls addObject:[NSThread isMainThread] ? @"dialog2-main" : @"dialog2-bg"];
}
+ (void)deleteCollectedDataOnDevice:(BOOL)a includingBundles:(BOOL)b completion:(void (^)(BOOL))c {
    [gSdkCalls addObject:[NSThread isMainThread] ? @"delete-main" : @"delete-bg"]; if (c) c(YES);
}
@end

// ---------------------------------------------------------------- managed-delegate double
@interface Delegate : NSObject <BGSNetWrapperDelegate>
@property(nonatomic) NSMutableArray *events;
@property(nonatomic) int reportCalls;
@property(nonatomic) BOOL callCompletionTwice;
@property(nonatomic) BOOL throwInReport;
@property(nonatomic) BOOL throwInRequest;
@property(nonatomic) BOOL throwInSecure;
@property(nonatomic) BOOL replyTwice;
@property(nonatomic) BOOL neverReply;
@property(nonatomic) NSMutableArray *requestOnMain;
@property(nonatomic, copy) void (^lateReply)(NSString *);
@property(nonatomic, strong) id secureAnswer;
@end
@implementation Delegate
- (instancetype)init { if ((self = [super init])) _events = [NSMutableArray array]; _requestOnMain = [NSMutableArray array]; return self; }
- (void)lifecycleEvent:(NSString *)name data:(id)data { [self.events addObject:name]; }
- (void)requestDataWithType:(NSString *)t reply:(void (^)(NSString *))reply {
    @synchronized (self) { [self.requestOnMain addObject:@([NSThread isMainThread])]; }
    if (self.throwInRequest) @throw [NSException exceptionWithName:@"X" reason:@"secret" userInfo:nil];
    if (self.neverReply) { self.lateReply = reply; return; }
    reply(@"first"); if (self.replyTwice) reply(@"second");
}
- (NSData *)secureRectanglesForDisplay:(NSInteger)d {
    if (self.throwInSecure) @throw [NSException exceptionWithName:@"X" reason:@"secret" userInfo:nil];
    return self.secureAnswer;
}
- (void)beforeReportCreated:(id<BGSReportContract>)r completion:(BGSCallback)c {
    self.reportCalls++;
    if (self.throwInReport) @throw [NSException exceptionWithName:@"X" reason:@"secret" userInfo:nil];
    c(); if (self.callCompletionTwice) c();
}
- (void)afterReportCreated:(id<BGSReportContract>)r completion:(BGSCallback)c { [self beforeReportCreated:r completion:c]; }
@end

@interface Callback : NSObject <BGSDataRequestResultCallback> @property(nonatomic) NSMutableArray *results; @end
@implementation Callback
- (instancetype)init { if ((self = [super init])) _results = [NSMutableArray array]; return self; }
- (void)onResult:(NSString *)data { [self.results addObject:data ?: [NSNull null]]; }
@end

static id<BugseeWrapper> W(void) { return gWrapper; }

int main(void) {
    @autoreleasepool {
        gSdkCalls = [NSMutableArray array];

        // 1. registered by +load before main(), type is the single constant, channel stored
        CHECK(gSetWrapperCalls == 1, "setWrapper calls before main: %d", gSetWrapperCalls);
        CHECK([[W() wrapperType] isEqualToString:@"DOTNET"], "type");
        CHECK([[W() wrapperType] isEqualToString:BGSNetBridge.wrapperType], "bridge type");
        CHECK([W() wrapperBuild] == nil && [W() context] == nil, "no build/context yet");
        CHECK([BGSNetBridge channel] == gFakeChannel, "channel stored from onWrapperChannelAvailable");
        [BGSNetBridge ensureRegistered];
        CHECK(gSetWrapperCalls == 1, "ensureRegistered is idempotent");

        Delegate *d = [Delegate new];
        [BGSNetBridge setDelegate:d];

        // 2. lifecycle: strip once, forward unknown / unprefixed unchanged
        [W() onLifecycleEvent:@"com.bugsee.lifecycle.Launched" data:nil];
        [W() onLifecycleEvent:@"com.bugsee.lifecycle.com.bugsee.lifecycle.X" data:@"id"];
        [W() onLifecycleEvent:@"com.bugsee.lifecycle.SomethingFromANewerSdk" data:nil];
        [W() onLifecycleEvent:@"other.event" data:nil];
        NSArray *want = @[@"Launched", @"com.bugsee.lifecycle.X", @"SomethingFromANewerSdk", @"other.event"];
        CHECK([d.events isEqualToArray:want], "events: %s", d.events.description.UTF8String);

        // 3. data requests answer exactly once, always
        Callback *cb = [Callback new]; d.replyTwice = YES;
        [W() requestDataWithType:@"vh" callback:cb];
        CHECK(cb.results.count == 1 && [cb.results[0] isEqual:@"first"], "reply once");
        cb = [Callback new]; d.throwInRequest = YES;
        [W() requestDataWithType:@"vh" callback:cb];
        CHECK(cb.results.count == 1 && cb.results[0] == [NSNull null], "throwing delegate -> nil once");
        [BGSNetBridge setDelegate:nil];
        cb = [Callback new];
        [W() requestDataWithType:@"vh" callback:cb];
        CHECK(cb.results.count == 1 && cb.results[0] == [NSNull null], "no delegate -> nil once");
        d.throwInRequest = NO; d.replyTwice = NO; [BGSNetBridge setDelegate:d];

        // 3b. the delegate runs on MAIN even when the SDK asks from another thread, without blocking that thread
        {
            d.neverReply = NO; [d.requestOnMain removeAllObjects];
            Callback *bg = [Callback new];
            dispatch_semaphore_t asked = dispatch_semaphore_create(0);
            __block NSUInteger delegateRunsAtReturn = 99;
            dispatch_async(dispatch_get_global_queue(QOS_CLASS_USER_INITIATED, 0), ^{
                [W() requestDataWithType:@"vh" callback:bg];
                @synchronized (d) { delegateRunsAtReturn = d.requestOnMain.count; }
                dispatch_semaphore_signal(asked);
            });
            // main is blocked here, not servicing its queue: a synchronous hop would deadlock
            CHECK(dispatch_semaphore_wait(asked, dispatch_time(DISPATCH_TIME_NOW, 5 * NSEC_PER_SEC)) == 0, "bg request returned without main");
            CHECK(delegateRunsAtReturn == 0, "delegate not run on the asking thread (%lu)", (unsigned long)delegateRunsAtReturn);
            for (int i = 0; i < 50 && bg.results.count < 1; i++) {
                [[NSRunLoop mainRunLoop] runUntilDate:[NSDate dateWithTimeIntervalSinceNow:0.02]];
            }
            CHECK(d.requestOnMain.count == 1 && [d.requestOnMain[0] boolValue], "delegate ran on main: %s", d.requestOnMain.description.UTF8String);
            CHECK(bg.results.count == 1 && [bg.results[0] isEqual:@"first"], "reply delivered once");
        }

        // 3c. watchdog: a delegate that neither replies nor throws gets nil within the bound; a late reply is ignored
        {
            d.neverReply = YES;
            Callback *wd = [Callback new];
            NSDate *t0 = [NSDate date];
            [W() requestDataWithType:@"vh" callback:wd];
            CHECK(wd.results.count == 0, "not answered immediately");
            while (wd.results.count < 1 && [[NSDate date] timeIntervalSinceDate:t0] < 3) {
                [[NSRunLoop mainRunLoop] runUntilDate:[NSDate dateWithTimeIntervalSinceNow:0.02]];
            }
            NSTimeInterval took = [[NSDate date] timeIntervalSinceDate:t0];
            CHECK(wd.results.count == 1 && wd.results[0] == [NSNull null], "watchdog replied nil once");
            CHECK(took >= 0.4 && took < 0.5, "watchdog bound ~450ms, took %.3f", took);
            if (d.lateReply) d.lateReply(@"late");
            [[NSRunLoop mainRunLoop] runUntilDate:[NSDate dateWithTimeIntervalSinceNow:0.1]];
            CHECK(wd.results.count == 1, "late reply ignored");
            d.neverReply = NO;
        }

        // 4. report hooks: completion exactly once; terminating is not forwarded; throwing still completes
        __block int done = 0;
        d.callCompletionTwice = YES;
        [W() onBeforeReportCreated:(id<BGSReportContract>)[NSNull null] isTerminating:NO completion:^{ done++; }];
        CHECK(done == 1 && d.reportCalls == 1, "forwarded, completed once (done=%d)", done);
        done = 0; d.reportCalls = 0;
        [W() onAfterReportCreated:(id<BGSReportContract>)[NSNull null] isTerminating:YES completion:^{ done++; }];
        CHECK(done == 1 && d.reportCalls == 0, "terminating: completed natively, not forwarded");
        done = 0; d.callCompletionTwice = NO; d.throwInReport = YES;
        [W() onBeforeReportCreated:(id<BGSReportContract>)[NSNull null] isTerminating:NO completion:^{ done++; }];
        CHECK(done == 1, "throwing hook still completes once");
        d.throwInReport = NO;

        // 5. secure rectangles: NSData only
        d.secureAnswer = [NSData dataWithBytes:"abcd" length:4];
        CHECK([W() secureRectanglesForDisplay:0] == d.secureAnswer, "NSData passes");
        d.secureAnswer = @"not data";
        { id r = [W() secureRectanglesForDisplay:0];
          CHECK(r != nil && ![r isKindOfClass:[NSData class]], "non-NSData must not become nil (SDK keeps previous)"); }
        d.throwInSecure = YES;
        { id r = [W() secureRectanglesForDisplay:0];
          CHECK(r != nil && ![r isKindOfClass:[NSData class]], "throwing delegate must not become nil"); }
        d.throwInSecure = NO; d.secureAnswer = nil;
        CHECK([W() secureRectanglesForDisplay:0] == nil, "delegate nil stays nil (clears)");

        // 6. identity refinement drops non-string context values
        [BGSNetBridge refineIdentityWithBuild:@"b1" context:(NSDictionary<NSString *, id> *)@{@"a": @"x", @"n": @1, (id)@2: @"k"}];
        CHECK([[W() wrapperBuild] isEqualToString:@"b1"], "build");
        CHECK([[W() context] isEqualToDictionary:@{@"a": @"x"}], "context filtered: %s", [W() context].description.UTF8String);
        CHECK(gSetWrapperCalls == 1, "refinement keeps the same registered object");

        // 7. launch options: wrapper_info always, crash signals only when supplied
        NSDictionary *o1 = [BGSNetBridge launchOptionsFromOptions:@{@"keep": @1, @"wrapper_info": @{@"type": @"UNITY"}} crashSignals:nil];
        CHECK([o1[@"wrapper_info"][@"type"] isEqualToString:@"DOTNET"], "wrapper_info replaced");
        CHECK([o1[@"wrapper_info"][@"version"] isEqualToString:BGSNetBridge.wrapperVersion], "version");
        CHECK([o1[@"wrapper_info"][@"build"] isEqualToString:@"b1"], "build in wrapper_info");
        CHECK([o1[@"keep"] isEqual:@1], "caller options kept");
        CHECK(o1[BugseeOptionCaptureCrashSignals] == nil, "no invented crash mask");
        NSDictionary *o2 = [BGSNetBridge launchOptionsFromOptions:nil crashSignals:@(0x3d)];
        CHECK([o2[BugseeOptionCaptureCrashSignals] isEqual:@(0x3d)], "explicit mask passed through");

        // 8. hops. Launch from a background thread while main is NOT servicing its queue: must return at once,
        //    and the SDK call must happen later, on main.
        dispatch_semaphore_t finished = dispatch_semaphore_create(0);
        __block BOOL returnedWhileMainBusy = NO;
        __block NSUInteger callsAtReturn = 99;
        dispatch_async(dispatch_get_global_queue(QOS_CLASS_USER_INITIATED, 0), ^{
            [BGSNetBridge launchWithToken:@"placeholder" options:nil crashSignals:nil started:nil];
            [BGSNetBridge stop:nil];
            [BGSNetBridge showReportDialogWithSummary:nil description:nil severity:BugseeSeverityLow labels:nil];
            [BGSNetBridge showReportDialogWithSummary:@"s" description:nil severity:BugseeSeverityLow labels:nil];
            [BGSNetBridge deleteCollectedDataIncludingIntermediate:NO includingBundles:NO completion:nil];
            callsAtReturn = gSdkCalls.count;  // main has not run anything yet (it is blocked right here)
            returnedWhileMainBusy = YES;
            dispatch_semaphore_signal(finished);
        });
        // Main thread waits for the background thread (not for the SDK): a synchronous hop would deadlock here.
        long timedOut = dispatch_semaphore_wait(finished, dispatch_time(DISPATCH_TIME_NOW, 5 * NSEC_PER_SEC));
        CHECK(timedOut == 0 && returnedWhileMainBusy, "background callers returned without waiting for main");
        CHECK(callsAtReturn == 0, "SDK was not entered synchronously from the bridge thread (%lu)", (unsigned long)callsAtReturn);
        CHECK(gSdkCalls.count == 0, "nothing ran on main yet");
        // Now let main run its queue.
        for (int i = 0; i < 50 && gSdkCalls.count < 5; i++) {
            [[NSRunLoop mainRunLoop] runUntilDate:[NSDate dateWithTimeIntervalSinceNow:0.02]];
        }
        NSArray *wantCalls = @[@"launch", @"stop-main", @"dialog-main", @"dialog2-main", @"delete-main"];
        CHECK([gSdkCalls isEqualToArray:wantCalls], "calls in order, all on main: %s", gSdkCalls.description.UTF8String);
        CHECK(gLaunchOnMain, "launch on main");
        CHECK(gSetWrapperCallsAtLaunch >= 1, "registered before launch");
        CHECK([gLaunchOptions[@"wrapper_info"][@"type"] isEqualToString:@"DOTNET"], "SDK got wrapper_info");

        // already on main: inline (the SDK call has run before the bridge call returns)
        [gSdkCalls removeAllObjects];
        [BGSNetBridge stop:nil];
        CHECK([gSdkCalls isEqualToArray:@[@"stop-main"]], "inline on main: %s", gSdkCalls.description.UTF8String);

        // empty token never reaches the SDK
        [gSdkCalls removeAllObjects];
        __block int started = -1;
        [BGSNetBridge launchWithToken:@"" options:nil crashSignals:nil started:^(BOOL ok) { started = ok; }];
        CHECK(started == 0 && gSdkCalls.count == 0, "empty token rejected without SDK call");
    }
    printf(gFailures == 0 ? "glue host tests: all passed\n" : "glue host tests: %d FAILED\n", gFailures);
    return gFailures == 0 ? 0 : 1;
}
