// HOST TEST STUB. Not the add-on and not the SDK: just the Objective-C shape of BugseeFeedback (the Swift class, as its
// generated header exports it) and +[Bugsee ext:], enough for glue/src/BGSNetFeedback.m to compile and run on macOS.
#import <Foundation/Foundation.h>

NS_ASSUME_NONNULL_BEGIN
@protocol BugseeFeedbackListener <NSObject>
- (void)onNewMessagesReceived:(NSArray<NSString *> *)messages;
- (void)onNewMessageSent:(NSString *)message;
@end

@interface BugseeFeedback : NSObject
+ (BugseeFeedback *)shared;
+ (void)register;
- (void)showFeedbackUI;
- (void)setGreeting:(nullable NSString *)greeting;
- (void)setListener:(nullable id<BugseeFeedbackListener>)listener;
@end

@interface Bugsee : NSObject
+ (nullable id)ext:(Class)extensionType;
@end
NS_ASSUME_NONNULL_END
