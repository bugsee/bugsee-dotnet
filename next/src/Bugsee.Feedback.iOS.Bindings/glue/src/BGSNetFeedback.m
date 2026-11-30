// See BGSNetFeedback.h. Compiled by scripts/build-feedback.sh as a target of the add-on's own package, so the Swift module
// is importable; the host test (scripts/test-glue-host.sh) compiles it against a stub instead.
#import "BGSNetFeedback.h"

#import <os/lock.h>

#if BGS_NET_FEEDBACK_HOST_TEST
#import "BugseeFeedbackStub.h"
#else
@import Bugsee;
@import BugseeFeedback;
#endif

#pragma mark - Main-thread hop

// Inline when already on main, otherwise an asynchronous dispatch. The glue never blocks a caller on the main queue.
static void BGSNetFeedbackRunOnMain(dispatch_block_t block) {
    if ([NSThread isMainThread]) {
        block();
    } else {
        dispatch_async(dispatch_get_main_queue(), block);
    }
}

#pragma mark - The listener the add-on talks to

@interface BGSNetFeedbackListener : NSObject <BugseeFeedbackListener>
@property(nonatomic, copy, nullable) void (^received)(NSArray<NSString *> *);
@property(nonatomic, copy, nullable) void (^sent)(NSString *);
@end

@implementation BGSNetFeedbackListener

- (void)onNewMessagesReceived:(NSArray<NSString *> *)messages {
    void (^block)(NSArray<NSString *> *) = self.received;
    if (block == nil) {
        return;
    }
    @try {
        block(messages);
    } @catch (NSException *exception) {
        // Swallowed on purpose and not logged: nothing a handler throws may reach the add-on or a log (workbook 1.6).
    }
}

- (void)onNewMessageSent:(NSString *)message {
    void (^block)(NSString *) = self.sent;
    if (block == nil) {
        return;
    }
    @try {
        block(message);
    } @catch (NSException *exception) {
    }
}

@end

// The add-on keeps its listener weakly; this is what keeps it alive. Replaced and cleared only under gBGSNetFeedbackLock,
// which is never taken from a callback (so it cannot be held across anything that waits).
static BGSNetFeedbackListener *gBGSNetFeedbackListener;
static os_unfair_lock gBGSNetFeedbackLock = OS_UNFAIR_LOCK_INIT;

#pragma mark - Public

@implementation BGSNetFeedback

+ (void)ensureRegistered {
    [BugseeFeedback register];
}

+ (BOOL)isAvailable {
    return [Bugsee ext:[BugseeFeedback class]] != nil;
}

+ (void)show {
    BGSNetFeedbackRunOnMain(^{
        [[BugseeFeedback shared] showFeedbackUI];
    });
}

+ (void)setGreeting:(NSString *)greeting {
    [[BugseeFeedback shared] setGreeting:[greeting copy]];
}

+ (void)setHandlersReceived:(void (^)(NSArray<NSString *> *))received sent:(void (^)(NSString *))sent {
    BGSNetFeedbackListener *listener = nil;
    if (received != nil || sent != nil) {
        listener = [BGSNetFeedbackListener new];
        listener.received = received;
        listener.sent = sent;
    }
    // Store and install under one lock hold, so two threads cannot store in one order and install in the other.
    os_unfair_lock_lock(&gBGSNetFeedbackLock);
    gBGSNetFeedbackListener = listener;
    [[BugseeFeedback shared] setListener:listener];
    os_unfair_lock_unlock(&gBGSNetFeedbackLock);
}

@end
