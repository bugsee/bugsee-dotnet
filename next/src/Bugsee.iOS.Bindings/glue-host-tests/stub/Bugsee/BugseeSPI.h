// HOST TEST STUB. Not the SDK. Just enough of Bugsee.h / BugseeSPI.h for glue/src/BGSNetBridge.m to
// compile and run on macOS, so the glue's own logic (once-guards, prefix strip, option building, main-thread
// hop) can be executed without a device. What the real SDK does is NOT exercised here.
#import <Foundation/Foundation.h>

NS_ASSUME_NONNULL_BEGIN
typedef void (^BGSCallback)(void);
typedef NS_ENUM(NSUInteger, BugseeSeverityLevel) { BugseeSeverityLow = 1, BugseeSeverityMedium = 2 };

@protocol BGSDataRequestResultCallback <NSObject>
- (void)onResult:(nullable NSString *)data;
@end
@protocol BGSWrapperChannel <NSObject>
@end
@protocol BGSReportContract <NSObject>
@end
@protocol BugseeWrapper <NSObject>
@property(nonatomic, copy, readonly) NSString *wrapperVersion;
@property(nonatomic, copy, readonly, nullable) NSString *wrapperBuild;
@property(nonatomic, copy, readonly) NSString *wrapperType;
@property(nonatomic, copy, readonly, nullable) NSDictionary<NSString *, NSString *> *context;
@optional
- (void)onLifecycleEvent:(NSString *)eventType data:(nullable id)data;
- (nullable NSData *)secureRectanglesForDisplay:(NSInteger)display;
- (void)onWrapperChannelAvailable:(id<BGSWrapperChannel>)channel;
- (void)requestDataWithType:(NSString *)dataType callback:(id<BGSDataRequestResultCallback>)callback;
- (void)onBeforeReportCreated:(id<BGSReportContract>)report isTerminating:(BOOL)isTerminating completion:(BGSCallback)completion;
- (void)onAfterReportCreated:(id<BGSReportContract>)report isTerminating:(BOOL)isTerminating completion:(BGSCallback)completion;
@end

extern NSString *const BugseeOptionCaptureCrashSignals;

@interface BugseeOptions : NSObject
@property(nonatomic, copy) NSDictionary *dictionary;
+ (nullable BugseeOptions *)optionsFrom:(nullable NSDictionary *)options;
@end

// Stub of the theme the SDK hands out (+[Bugsee getAppearance]); colours are `id` here (UIColor on a device).
@interface BugseeTheme : NSObject
@property(nonatomic, strong) id reportTextColor;
@property(nonatomic, copy) NSString *reportSummaryPlaceholder;
@property(nonatomic, strong) id feedbackBarsColor;
@property(nonatomic, strong, readonly) id mainBugseeColor;
@property(nonatomic, strong) id internalThing;
@end

@interface Bugsee : NSObject
// 7.2.0 SPI: YES while the calling thread is inside a report-handler call whose completion the SDK waits for.
@property(class, nonatomic, readonly) BOOL reportHandlerCompletionAwaited;
+ (BugseeTheme *)getAppearance;
+ (void)captureViewHierarchy;
+ (void)addSecureView:(id)view;
+ (void)removeSecureView:(id)view;
+ (void)addSecureWebView:(nullable id)webView;
+ (void)setWrapper:(nullable id<BugseeWrapper>)wrapper;
+ (nullable Bugsee *)launchWithToken:(NSString *)appToken options:(nullable BugseeOptions *)options started:(nullable void (^)(BOOL))started;
+ (void)relaunchWithOptions:(nullable BugseeOptions *)options started:(nullable void (^)(BOOL))started;
+ (void)stop:(nullable void (^)(void))completion;
+ (void)showReportDialog;
+ (void)showReportDialogWithSummary:(NSString *)summ description:(NSString *)descr severity:(BugseeSeverityLevel)level labels:(nullable NSArray<NSString *> *)labels;
+ (void)deleteCollectedDataOnDevice:(BOOL)includingIntermediate includingBundles:(BOOL)includingBundles completion:(nullable void (^)(BOOL))completion;
@end
NS_ASSUME_NONNULL_END
