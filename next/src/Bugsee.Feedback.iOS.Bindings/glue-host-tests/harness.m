// Host harness for glue/src/BGSNetFeedback.m against a STUB of the add-on (stub/BugseeFeedbackStub.h).
// Run with scripts/test-glue-host.sh. Evidence about the glue's own logic only: not about the real add-on, the UI or a device.
#import <Foundation/Foundation.h>
#import "BugseeFeedbackStub.h"
#import "BGSNetFeedback.h"

static int gFailures = 0;
#define CHECK(cond, ...) do { if (!(cond)) { gFailures++; printf("FAIL line %d: %s -- ", __LINE__, #cond); printf(__VA_ARGS__); printf("\n"); } } while (0)

// ---------------------------------------------------------------- stub add-on
static NSMutableArray<NSString *> *gCalls;
static BugseeFeedback *gShared;
static BOOL gExtPresent = YES;

@implementation BugseeFeedback {
    __weak id<BugseeFeedbackListener> _listener;   // weak, exactly like the real add-on
}
+ (BugseeFeedback *)shared { static BugseeFeedback *s; static dispatch_once_t o; dispatch_once(&o, ^{ s = [BugseeFeedback new]; }); gShared = s; return s; }
+ (void)register { [gCalls addObject:@"register"]; }
- (void)showFeedbackUI { [gCalls addObject:[NSThread isMainThread] ? @"show-main" : @"show-bg"]; }
- (void)setGreeting:(NSString *)greeting { [gCalls addObject:[@"greeting:" stringByAppendingString:greeting ?: @"(nil)"]]; }
- (void)setListener:(id<BugseeFeedbackListener>)listener { _listener = listener; [gCalls addObject:listener ? @"listener:set" : @"listener:nil"]; }
- (id<BugseeFeedbackListener>)listener { return _listener; }
@end

@implementation Bugsee
+ (id)ext:(Class)extensionType { return gExtPresent ? [BugseeFeedback shared] : nil; }
@end

int main(void) {
    @autoreleasepool {
        gCalls = [NSMutableArray array];

        // 1. register goes to the add-on's own call; availability is the SDK's registry answer
        [BGSNetFeedback ensureRegistered];
        CHECK([gCalls isEqualToArray:@[@"register"]], "register: %s", gCalls.description.UTF8String);
        CHECK([BGSNetFeedback isAvailable], "available when the SDK holds the extension");
        gExtPresent = NO;
        CHECK(![BGSNetFeedback isAvailable], "not available when it does not");
        gExtPresent = YES;

        // 2. greeting passes through, nil clears
        [gCalls removeAllObjects];
        [BGSNetFeedback setGreeting:@"hello"];
        [BGSNetFeedback setGreeting:nil];
        NSArray *wantGreeting = @[@"greeting:hello", @"greeting:(nil)"];
        CHECK([gCalls isEqualToArray:wantGreeting], "greeting: %s", gCalls.description.UTF8String);

        // 3. show: inline on main, otherwise an asynchronous hop that never blocks the caller
        [gCalls removeAllObjects];
        [BGSNetFeedback show];
        CHECK([gCalls isEqualToArray:@[@"show-main"]], "inline on main: %s", gCalls.description.UTF8String);
        [gCalls removeAllObjects];
        dispatch_semaphore_t returned = dispatch_semaphore_create(0);
        __block NSUInteger callsAtReturn = 99;
        dispatch_async(dispatch_get_global_queue(QOS_CLASS_USER_INITIATED, 0), ^{
            [BGSNetFeedback show];
            callsAtReturn = gCalls.count;
            dispatch_semaphore_signal(returned);
        });
        // main is NOT servicing its queue here: a synchronous hop would deadlock
        CHECK(dispatch_semaphore_wait(returned, dispatch_time(DISPATCH_TIME_NOW, 5 * NSEC_PER_SEC)) == 0, "show returned without main");
        CHECK(callsAtReturn == 0, "the add-on was not entered from the calling thread");
        for (int i = 0; i < 50 && gCalls.count < 1; i++) { [[NSRunLoop mainRunLoop] runUntilDate:[NSDate dateWithTimeIntervalSinceNow:0.02]]; }
        CHECK([gCalls isEqualToArray:@[@"show-main"]], "bg show lands on main: %s", gCalls.description.UTF8String);

        // 4. handlers: the glue holds the listener strongly (the add-on holds it weakly) and forwards both callbacks
        [gCalls removeAllObjects];
        __block NSArray *received = nil; __block NSString *sent = nil;
        [BGSNetFeedback setHandlersReceived:^(NSArray<NSString *> *texts) { received = texts; }
                                       sent:^(NSString *text) { sent = text; }];
        CHECK([gCalls isEqualToArray:@[@"listener:set"]], "listener installed: %s", gCalls.description.UTF8String);
        id<BugseeFeedbackListener> l = [[BugseeFeedback shared] performSelector:@selector(listener)];
        CHECK(l != nil, "the weakly held listener is still alive (the glue retains it)");
        [l onNewMessagesReceived:@[@"a", @"b"]];
        [l onNewMessageSent:@"mine"];
        CHECK([received isEqualToArray:(@[@"a", @"b"])] && [sent isEqualToString:@"mine"], "callbacks forwarded");

        // a throwing handler never escapes into the add-on
        [BGSNetFeedback setHandlersReceived:^(NSArray<NSString *> *t) { @throw [NSException exceptionWithName:@"X" reason:@"secret" userInfo:nil]; }
                                       sent:^(NSString *t) { @throw [NSException exceptionWithName:@"X" reason:@"secret" userInfo:nil]; }];
        l = [[BugseeFeedback shared] performSelector:@selector(listener)];
        BOOL escaped = NO;
        @try { [l onNewMessagesReceived:@[@"x"]]; [l onNewMessageSent:@"y"]; } @catch (NSException *e) { escaped = YES; }
        CHECK(!escaped, "an exception in a handler does not reach the add-on");

        // replacing: the newest handlers win; only a received handler is fine
        [gCalls removeAllObjects];
        __block int newest = 0;
        [BGSNetFeedback setHandlersReceived:^(NSArray<NSString *> *t) { newest++; } sent:nil];
        l = [[BugseeFeedback shared] performSelector:@selector(listener)];
        [l onNewMessagesReceived:@[@"z"]];
        [l onNewMessageSent:@"ignored: no sent handler"];
        CHECK(newest == 1, "newest handler used");

        // nil and nil clears the add-on's listener and releases ours
        [gCalls removeAllObjects];
        [BGSNetFeedback setHandlersReceived:nil sent:nil];
        CHECK([gCalls isEqualToArray:@[@"listener:nil"]], "cleared: %s", gCalls.description.UTF8String);
        CHECK([[BugseeFeedback shared] performSelector:@selector(listener)] == nil, "nothing keeps the cleared listener alive");
    }
    printf(gFailures == 0 ? "feedback glue host tests: all passed\n" : "feedback glue host tests: %d FAILED\n", gFailures);
    return gFailures == 0 ? 0 : 1;
}
