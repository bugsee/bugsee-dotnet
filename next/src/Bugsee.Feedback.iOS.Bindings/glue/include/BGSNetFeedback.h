// Hand-written glue between the Bugsee Feedback add-on (a Swift source package, built by scripts/build-feedback.sh) and the
// .NET binding. Why this is native and not a direct binding of the add-on's classes:
//   - the add-on's classes are Swift: their Objective-C RUNTIME names are mangled (_TtC14BugseeFeedback14BugseeFeedback), so a
//     [BaseType (Name = "BugseeFeedback")] would not resolve at run time; the Objective-C module import below uses the right name;
//   - the add-on holds its listener WEAKLY, so something must own it for as long as the managed side wants callbacks;
//   - presenting the feedback UI touches UIKit and must hop to the main thread.
//
// Privacy (workbook 1.6): this library writes no log lines and builds no error text; a handler that throws is swallowed.
#import <Foundation/Foundation.h>

NS_ASSUME_NONNULL_BEGIN

@interface BGSNetFeedback : NSObject

/// Registers the add-on with the core SDK through the add-on's own call (idempotent on the core side). The add-on's
/// auto-registration shim already does this at image load; this is the guaranteed fallback and must run BEFORE launch.
+ (void)ensureRegistered;

/// True when the core SDK holds the feedback extension right now (it is registered and the SDK knows it).
+ (BOOL)isAvailable;

/// Presents the feedback UI. Runs inline on the main thread, asynchronously otherwise. Never blocks the caller.
+ (void)show;

/// The greeting shown at the top of an empty conversation; nil clears it.
+ (void)setGreeting:(nullable NSString *)greeting;

/// Installs the callbacks for inbound messages and for a message the user sent. Either may be nil. Both nil removes the
/// listener. The glue keeps the listener (and so the blocks) alive until it is replaced or removed, because the add-on keeps
/// it weakly. A block that throws never reaches the add-on. Callbacks arrive on the main queue (the add-on's own choice).
+ (void)setHandlersReceived:(nullable void (^)(NSArray<NSString *> *texts))received
                       sent:(nullable void (^)(NSString *text))sent;

@end

NS_ASSUME_NONNULL_END
