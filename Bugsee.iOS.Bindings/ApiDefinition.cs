using System;
using System.Runtime.InteropServices;
using BugseePlugin;

#if __UNIFIED__
using ObjCRuntime;
using Foundation;
using UIKit;
#else
using MonoTouch.ObjCRuntime;
using MonoTouch.Foundation;
using MonoTouch.UIKit;
using CGSize = global::System.Drawing.SizeF;
using nuint = global::System.UInt32;
#endif

namespace BugseePlugin.iOS.Bindings
{
    // The first step to creating a binding is to add your native library ("libNativeLibrary.a")
    // to the project by right-clicking (or Control-clicking) the folder containing this source
    // file and clicking "Add files..." and then simply select the native library (or libraries)
    // that you want to bind.
    //
    // When you do that, you'll notice that MonoDevelop generates a code-behind file for each
    // native library which will contain a [LinkWith] attribute. VisualStudio auto-detects the
    // architectures that the native library supports and fills in that information for you,
    // however, it cannot auto-detect any Frameworks or other system libraries that the
    // native library may depend on, so you'll need to fill in that information yourself.
    //
    // Once you've done that, you're ready to move on to binding the API...
    //
    //
    // Here is where you'd define your API definition for the native Objective-C library.
    //
    // For example, to bind the following Objective-C class:
    //
    //     @interface Widget : NSObject {
    //     }
    //
    // The C# binding would look like this:
    //
    //     [BaseType (typeof (NSObject))]
    //     interface Widget {
    //     }
    //
    // To bind Objective-C properties, such as:
    //
    //     @property (nonatomic, readwrite, assign) CGPoint center;
    //
    // You would add a property definition in the C# interface like so:
    //
    //     [Export ("center")]
    //     CGPoint Center { get; set; }
    //
    // To bind an Objective-C method, such as:
    //
    //     -(void) doSomething:(NSObject *)object atIndex:(NSInteger)index;
    //
    // You would add a method definition to the C# interface like so:
    //
    //     [Export ("doSomething:atIndex:")]
    //     void DoSomething (NSObject object, int index);
    //
    // Objective-C "constructors" such as:
    //
    //     -(id)initWithElmo:(ElmoMuppet *)elmo;
    //
    // Can be bound as:
    //
    //     [Export ("initWithElmo:")]
    //     IntPtr Constructor (ElmoMuppet elmo);
    //
    // For more information, see https://aka.ms/ios-binding
    //


    // typedef void (^BugseeRCTLogFunction)(NSInteger, NSInteger, NSString *, NSNumber *, NSString *);
    [Internal]
    internal delegate void BugseeRCTLogFunction(nint arg0, nint arg1, string arg2, NSNumber arg3, string arg4);

    // @interface BugseeLogger : NSObject
    [Internal]
    [BaseType(typeof(NSObject))]
    internal interface BugseeLogger
    {
        // +(instancetype)sharedInstance;
        [Static]
        [Export("sharedInstance")]
        BugseeLogger SharedInstance();

        // @property (nonatomic, strong) id logFormatter;
        [Export("logFormatter", ArgumentSemantic.Strong)]
        NSObject LogFormatter { get; set; }
    }

    // typedef void (^BugseeNetworkFilterDecisionBlock)(BugseeNetworkEvent * _Nullable);
    [Internal]
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    internal delegate void BugseeNetworkFilterDecisionBlock(IntPtr netEvent);
    // Below is original (ObjectiveSharpie generated variant)
    // public delegate void BugseeNetworkFilterDecisionBlock([NullAllowed] BugseeNetworkEvent arg0);

    // typedef void (^BugseeNetworkEventFilterBlock)(BugseeNetworkEvent * _Nonnull, BugseeNetworkFilterDecisionBlock _Nonnull);
    // NOTE: [BlockDelegate] is the key attr here. Without it calling back decisionBlock fails.
    [Internal]
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    internal delegate void BugseeNetworkEventFilterBlock(IntPtr netEventPtr, [BlockCallback] BugseeNetworkFilterDecisionBlock arg1);

    [Internal]
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    internal delegate void BugseeLogFilterDecisionBlock(BugseeLogEvent logEvent);

    [Internal]
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    internal delegate void BugseeLogEventFilterBlock(IntPtr netEventPtr, [BlockCallback] BugseeLogFilterDecisionBlock arg1);

    [Internal]
    internal delegate void BugseeStopBlockHandler();

    [Internal]
    internal delegate void BugseeStartedBlockHandler(bool success);

    [Internal]
    internal delegate void BugseeDataDeletionBlockHandler(bool success);

    [Internal]
    internal delegate void BugseeLogExceptionBlockHandler();

    [Internal]
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    internal delegate void BugseeReportCreationHandler(IntPtr reportPtr);

    [Internal]
    [Static]
    internal partial interface Constants
    {
        // extern NSString *const _Nonnull BugseeStyleDefault; 
        [Field("BugseeStyleDefault", "__public")]
        NSString BugseeStyleDefault { get; }

        // extern NSString *const _Nonnull BugseeStyleDark;
        [Field("BugseeStyleDark", "__public")]
        NSString BugseeStyleDark { get; }

        // extern NSString *const _Nonnull BugseeStyleBasedOnStatusBarStyle;
        [Field("BugseeStyleBasedOnStatusBarStyle", "__public")]
        NSString BugseeStyleBasedOnStatusBarStyle { get; }

        // extern NSString *const _Nonnull BugseeShakeToReportKey;
        [Field("BugseeShakeToReportKey", "__public")]
        NSString BugseeShakeToReportKey { get; }

        // extern NSString *const _Nonnull BugseeMaxRecordingTimeKey;
        [Field("BugseeMaxRecordingTimeKey", "__public")]
        NSString BugseeMaxRecordingTimeKey { get; }

        // extern NSString *const _Nonnull BugseeScreenshotToReportKey;
        [Field("BugseeScreenshotToReportKey", "__public")]
        NSString BugseeScreenshotToReportKey { get; }

        // extern NSString *const _Nonnull BugseeCrashReportKey;
        [Field("BugseeCrashReportKey", "__public")]
        NSString BugseeCrashReportKey { get; }

        // extern NSString *const _Nonnull BugseeKillDetectionKey;
        [Field("BugseeKillDetectionKey", "__public")]
        NSString BugseeKillDetectionKey { get; }

        // extern NSString *const _Nonnull BugseeViewHierarchyEnabledKey;
        [Field("BugseeViewHierarchyEnabledKey", "__public")]
        NSString BugseeViewHierarchyEnabledKey { get; }

        // extern NSString *const _Nonnull BugseeFrameRateKey;
        // [Field("BugseeFrameRateKey", "__public")]
        // NSString BugseeFrameRateKey { get; }

        // extern NSString *const _Nonnull BugseeMaxFrameRateKey;
        [Field("BugseeMaxFrameRateKey", "__public")]
        NSString BugseeMaxFrameRateKey { get; }

        // extern NSString *const _Nonnull BugseeMinFrameRateKey;
        [Field("BugseeMinFrameRateKey", "__public")]
        NSString BugseeMinFrameRateKey { get; }

        // extern NSString *const _Nonnull BugseeMonitorNetworkKey;
        [Field("BugseeMonitorNetworkKey", "__public")]
        NSString BugseeMonitorNetworkKey { get; }

        // extern NSString *const _Nonnull BugseeStatusBarInfoKey;
        [Field("BugseeStatusBarInfoKey", "__public")]
        NSString BugseeStatusBarInfoKey { get; }

        // extern NSString *const _Nonnull BugseeVideoEnabledKey;
        [Field("BugseeVideoEnabledKey", "__public")]
        NSString BugseeVideoEnabledKey { get; }

        // extern NSString *const _Nonnull BugseeStyleKey;
        [Field("BugseeStyleKey", "__public")]
        NSString BugseeStyleKey { get; }

        // extern NSString *const _Nonnull BugseeEnableMachExceptionsKey;
        [Field("BugseeEnableMachExceptionsKey", "__public")]
        NSString BugseeEnableMachExceptionsKey { get; }

        // extern NSString *const _Nonnull BugseeReportPrioritySelectorKey;
        [Field("BugseeReportPrioritySelectorKey", "__public")]
        NSString BugseeReportPrioritySelectorKey { get; }

        // extern NSString *const _Nonnull BugseeDefaultCrashPriorityKey;
        [Field("BugseeDefaultCrashPriorityKey", "__public")]
        NSString BugseeDefaultCrashPriorityKey { get; }

        // extern NSString *const _Nonnull BugseeDefaultBugPriorityKey;
        [Field("BugseeDefaultBugPriorityKey", "__public")]
        NSString BugseeDefaultBugPriorityKey { get; }

        // extern NSString *const _Nonnull BugseeCaptureLogsKey;
        [Field("BugseeCaptureLogsKey", "__public")]
        NSString BugseeCaptureLogsKey { get; }

        // extern NSString *const _Nonnull BugseeNetworkBodySizeTooLarge;
        [Field("BugseeNetworkBodySizeTooLarge", "__public")]
        NSString BugseeNetworkBodySizeTooLarge { get; }

        // extern NSString *const _Nonnull BugseeNetworkBodyUnsupportedContentType;
        [Field("BugseeNetworkBodyUnsupportedContentType", "__public")]
        NSString BugseeNetworkBodyUnsupportedContentType { get; }

        // extern NSString *const _Nonnull BugseeNetworkBodyNoContentType;
        [Field("BugseeNetworkBodyNoContentType", "__public")]
        NSString BugseeNetworkBodyNoContentType { get; }

        // extern NSString *const _Nonnull BugseeNetworkBodyCantReadData;
        [Field("BugseeNetworkBodyCantReadData", "__public")]
        NSString BugseeNetworkBodyCantReadData { get; }

        // extern NSString *const _Nonnull BugseeNetworkEventBegin;
        [Field("BugseeNetworkEventBegin", "__public")]
        NSString BugseeNetworkEventBegin { get; }

        // extern NSString *const _Nonnull BugseeNetworkEventComplete;
        [Field("BugseeNetworkEventComplete", "__public")]
        NSString BugseeNetworkEventComplete { get; }

        // extern NSString *const _Nonnull BugseeNetworkEventCancel;
        [Field("BugseeNetworkEventCancel", "__public")]
        NSString BugseeNetworkEventCancel { get; }

        // extern NSString *const _Nonnull BugseeNetworkEventError;
        [Field("BugseeNetworkEventError", "__public")]
        NSString BugseeNetworkEventError { get; }

        // extern NSString *const _Nonnull BugseeReportTypeBug;
        [Field("BugseeReportTypeBug", "__public")]
        NSString BugseeReportTypeBug { get; }

        // extern NSString *const _Nonnull BugseeReportTypeCrash;
        [Field("BugseeReportTypeCrash", "__public")]
        NSString BugseeReportTypeCrash { get; }

        // extern NSString *const _Nonnull BugseeReportTypeError;
        [Field("BugseeReportTypeError", "__public")]
        NSString BugseeReportTypeError { get; }
    }

    // @interface BugseeAttachment : NSObject
    [Internal]
    [BaseType(typeof(NSObject))]
    internal interface BugseeAttachment
    {
        // +(instancetype _Nullable)attachmentWithName:(NSString * _Nonnull)name filename:(NSString * _Nonnull)filename data:(NSData * _Nonnull)data;
        [Static]
        [Export("attachmentWithName:filename:data:")]
        [return: NullAllowed]
        BugseeAttachment AttachmentWithName(string name, string filename, NSData data);

        // @property (nonatomic, strong) NSString * _Nonnull name;
        [Export("name", ArgumentSemantic.Strong)]
        string Name { get; set; }

        // @property (nonatomic, strong) NSString * _Nonnull filename;
        [Export("filename", ArgumentSemantic.Strong)]
        string Filename { get; set; }

        // @property (nonatomic, strong) NSData * _Nonnull data;
        [Export("data", ArgumentSemantic.Strong)]
        NSData Data { get; set; }
    }

    // @interface BugseeReport : NSObject
    [Internal]
    [BaseType(typeof(NSObject))]
    internal interface BugseeReport
    {
        // @property (nonatomic, strong) NSString * type;
        [Export("type", ArgumentSemantic.Strong)]
        string Type { get; set; }

        // @property (nonatomic) BugseeSeverityLevel severity;
        [Export("severity", ArgumentSemantic.Assign)]
        BugseeSeverityLevel Severity { get; set; }
    }

    [Internal]
    [BaseType(typeof(NSObject))]
    internal interface BugseeExtendedReport
    {
        [Export("summary", ArgumentSemantic.Strong)]
        string Summary { get; }

        [Export("reportDescription", ArgumentSemantic.Strong)]
        string ReportDescription { get; }

        [Export("labels", ArgumentSemantic.Strong)]
        NSArray Labels { get; set; }

        [Export("attributes", ArgumentSemantic.Strong)]
        NSDictionary Attributes { get; }

        [Export("severity", ArgumentSemantic.Assign)]
        BugseeSeverityLevel Severity { get; }

        [Export("screenshot", ArgumentSemantic.Strong)]
        UIImage Screenshot { get; }

        // - (void)setSummary:(NSString *_Nullable)summary NS_SWIFT_NAME(setSummary(_:));
        [Export("setSummary:")]
        void SetSummary([NullAllowed] string summary);

        // - (void)setScreenshot:(UIImage *_Nullable)screenshot NS_SWIFT_NAME(setScreenshot(_:));
        [Export("setScreenshot:")]
        void SetScreenshot([NullAllowed] UIImage screenshot);

        // - (void)setDescription:(NSString *_Nullable)description NS_SWIFT_NAME(setDescription(_:));
        [Export("setDescription:")]
        void SetDescription([NullAllowed] string description);

        // - (void)setAttribute:(NSString *_Nonnull)key withValue:(id _Nonnull)value NS_SWIFT_NAME(setAttribute(_:value:));
        [Export("setAttribute:withValue:")]
        void SetAttribute(string key, NSObject value);

        // - (void)setSeverity:(BugseeSeverityLevel)severity NS_SWIFT_NAME(setSeverity(_:));
        [Export("setSeverity:")]
        void SetSeverity(BugseeSeverityLevel severity);

    }

    // @interface BugseeNetworkEvent : NSObject
    [Internal]
    [BaseType(typeof(NSObject))]
    internal interface BugseeNetworkEvent
    {
        // @property (nonatomic, strong) NSString * _Nullable ID;
        [NullAllowed, Export("ID", ArgumentSemantic.Strong)]
        string ID { get; set; }

        // @property (nonatomic, assign) BugseeNetworkType type;
        [Export("type")]
        BugseeNetworkType NetworkType { get; set; }

        // @property (nonatomic, strong) NSString * _Nullable url;
        [NullAllowed, Export("url", ArgumentSemantic.Strong)]
        string Url { get; set; }

        // @property (nonatomic, strong) NSString * _Nullable redirectedFromURL;
        [NullAllowed, Export("redirectedFromURL", ArgumentSemantic.Strong)]
        string RedirectedFromURL { get; set; }

        // @property (nonatomic, strong) NSData * _Nullable body;
        [NullAllowed, Export("body", ArgumentSemantic.Strong)]
        NSData Body { get; set; }

        // @property (nonatomic, strong) NSDictionary * _Nullable error;
        [NullAllowed, Export("error", ArgumentSemantic.Strong)]
        NSDictionary Error { get; set; }

        // @property (nonatomic, strong) NSDictionary * _Nullable headers;
        [NullAllowed, Export("headers", ArgumentSemantic.Strong)]
        NSDictionary Headers { get; set; }

        // @property (nonatomic, strong) NSString * _Nonnull method;
        [Export("method", ArgumentSemantic.Strong)]
        string Method { get; set; }

        // @property (nonatomic, strong) NSString * _Nullable noBodyReason;
        [NullAllowed, Export("noBodyReason", ArgumentSemantic.Strong)]
        string NoBodyReason { get; set; }

        // @property (nonatomic, assign) int64_t dataSize;
        [Export("dataSize")]
        ulong ByteSize { get; set; }

        // @property (nonatomic, strong) NSString * _Nonnull bugseeNetworkEventType;
        [Export("bugseeNetworkEventType", ArgumentSemantic.Strong)]
        string BugseeNetworkEventType { get; set; }

        // @property (assign, nonatomic) NSInteger responseCode;
        [Export("responseCode")]
        nint ResponseCode { get; set; }

        // @property (nonatomic, assign) BOOL override;
        [Export("override")]
        bool Override { get; set; }

        // @property (nonatomic, assign) NSTimeInterval timestamp;
        [Export("timestamp")]
        double Timestamp { get; set; }

        // @property (readonly, assign, nonatomic) BOOL urlChanged;
        [Export("urlChanged")]
        bool UrlChanged { get; }

        // @property (readonly, assign, nonatomic) BOOL rURLChanged;
        [Export("rURLChanged")]
        bool RURLChanged { get; }

        // @property (readonly, assign, nonatomic) BOOL bodyChanged;
        [Export("bodyChanged")]
        bool BodyChanged { get; }

        // @property (readonly, assign, nonatomic) BOOL errorChanged;
        [Export("errorChanged")]
        bool ErrorChanged { get; }

        // @property (readonly, assign, nonatomic) BOOL headersChanged;
        [Export("headersChanged")]
        bool HeadersChanged { get; }

        // + (instancetype _Nonnull )eventWithID:(NSString *_Nonnull)ID
        //      HTTPmethod:(NSString *_Nullable) method
        //            type:(BugseeNetworkType) networkType
        // bugseeEventType:(NSString *_Nullable) eventType
        //             url:(NSString *_Nullable) urlStr
        //   redirectedUrl:(NSString *_Nullable) redirectedUrl
        //            body:(NSData *_Nullable)body
        //           error:(NSDictionary*_Nullable)error
        //         headers:(NSDictionary*_Nullable)headers
        //    noBodyReason:(NSString*_Nullable)noBodyReason
        //        dataSize:(int64_t)dataSize
        //    responseCode:(NSInteger)responseCode;
        [Static]
        [Export("eventWithID:HTTPmethod:type:bugseeEventType:url:redirectedUrl:body:error:headers:noBodyReason:dataSize:responseCode:")]
        BugseeNetworkEvent Create(
            string id,
            [NullAllowed]
            string method,
            BugseeNetworkType networkType,
            [NullAllowed]
            string eventType,
            [NullAllowed]
            string url,
            [NullAllowed]
            string redirectedUrl,
            [NullAllowed]
            NSData body,
            [NullAllowed]
            NSDictionary error,
            [NullAllowed]
            NSDictionary headers,
            [NullAllowed]
            string noBodyReason,
            nint dataSize,
            nint responseCode
        );
    }

    // @interface BugseeLogEvent : NSObject
    [Internal]
    [BaseType(typeof(NSObject))]
    internal interface BugseeLogEvent
    {
        // @property (nonatomic, strong) NSString * text;
        [Export("text", ArgumentSemantic.Strong)]
        string Text { get; set; }

        // @property (nonatomic, assign) NSTimeInterval timestamp;
        [Export("timestamp")]
        double Timestamp { get; set; }

        // @property (nonatomic, assign) BugseeLogLevel level;
        [Export("level")]
        BugseeLogLevel Level { get; set; }

        // @property (nonatomic, strong) NSString * subsystem;
        [Export("subsystem", ArgumentSemantic.Strong)]
        string Subsystem { get; set; }

        // @property (nonatomic, strong) NSString * category;
        [Export("category", ArgumentSemantic.Strong)]
        string Category { get; set; }
    }

    // @interface BugseeTheme : NSObject
    [BaseType(typeof(NSObject))]
    interface BugseeTheme
    {
        // +(instancetype)shared;
        [Static]
        [Export("shared")]
        BugseeTheme Shared();

        // @property (assign, nonatomic) BugseeStyle style;
        [Export("style", ArgumentSemantic.Assign)]
        BugseeStyle Style { get; set; }

        // @property (nonatomic, strong) UIColor * reportCellBackgroundColor;
        [Export("reportCellBackgroundColor", ArgumentSemantic.Strong)]
        UIColor ReportCellBackgroundColor { get; set; }

        // @property (nonatomic, strong) UIColor * reportVersionColor;
        [Export("reportVersionColor", ArgumentSemantic.Strong)]
        UIColor ReportVersionColor { get; set; }

        // @property (nonatomic, strong) UIColor * reportTextColor;
        [Export("reportTextColor", ArgumentSemantic.Strong)]
        UIColor ReportTextColor { get; set; }

        // @property (nonatomic, strong) UIColor * reportSendButtonColor;
        [Export("reportSendButtonColor", ArgumentSemantic.Strong)]
        UIColor ReportSendButtonColor { get; set; }

        // @property (nonatomic, strong) UIColor * reportPlaceholderColor;
        [Export("reportPlaceholderColor", ArgumentSemantic.Strong)]
        UIColor ReportPlaceholderColor { get; set; }

        // @property (nonatomic, strong) UIColor * reportNavigationBarColor;
        [Export("reportNavigationBarColor", ArgumentSemantic.Strong)]
        UIColor ReportNavigationBarColor { get; set; }

        // @property (nonatomic, strong) UIColor * reportBackgroundColor;
        [Export("reportBackgroundColor", ArgumentSemantic.Strong)]
        UIColor ReportBackgroundColor { get; set; }

        // @property (nonatomic, strong) UIColor * reportCloseButtonColor;
        [Export("reportCloseButtonColor", ArgumentSemantic.Strong)]
        UIColor ReportCloseButtonColor { get; set; }

        [Export("reportSummaryPlaceholder", ArgumentSemantic.Strong)]
        NSString ReportSummaryPlaceholder { get; set; }

        [Export("reportDescriptionPlaceholder", ArgumentSemantic.Strong)]
        NSString ReportDescriptionPlaceholder { get; set; }

        [Export("reportEmailPlaceholder", ArgumentSemantic.Strong)]
        NSString ReportEmailPlaceholder { get; set; }

        [Export("reportLabelsPlaceholder", ArgumentSemantic.Strong)]
        NSString ReportLabelsPlaceholder { get; set; }

        // @property (nonatomic, strong) UIColor * feedbackBarsColor;
        [Export("feedbackBarsColor", ArgumentSemantic.Strong)]
        UIColor FeedbackBarsColor { get; set; }

        // @property (nonatomic, strong) UIColor * feedbackBackgroundColor;
        [Export("feedbackBackgroundColor", ArgumentSemantic.Strong)]
        UIColor FeedbackBackgroundColor { get; set; }

        // @property (nonatomic, strong) UIColor * feedbackIncomingBubbleColor;
        [Export("feedbackIncomingBubbleColor", ArgumentSemantic.Strong)]
        UIColor FeedbackIncomingBubbleColor { get; set; }

        // @property (nonatomic, strong) UIColor * feedbackOutgoingBubbleColor;
        [Export("feedbackOutgoingBubbleColor", ArgumentSemantic.Strong)]
        UIColor FeedbackOutgoingBubbleColor { get; set; }

        // @property (nonatomic, strong) UIColor * feedbackIncomingTextColor;
        [Export("feedbackIncomingTextColor", ArgumentSemantic.Strong)]
        UIColor FeedbackIncomingTextColor { get; set; }

        // @property (nonatomic, strong) UIColor * feedbackOutgoingTextColor;
        [Export("feedbackOutgoingTextColor", ArgumentSemantic.Strong)]
        UIColor FeedbackOutgoingTextColor { get; set; }

        // @property (nonatomic, strong) UIColor * feedbackTitleTextColor;
        [Export("feedbackTitleTextColor", ArgumentSemantic.Strong)]
        UIColor FeedbackTitleTextColor { get; set; }

        // @property (nonatomic, strong) UIColor * feedbackEmailSkipColor;
        [Export("feedbackEmailSkipColor", ArgumentSemantic.Strong)]
        UIColor FeedbackEmailSkipColor { get; set; }

        // @property (nonatomic, strong) UIColor * feedbackEmailBackgroundColor;
        [Export("feedbackEmailBackgroundColor", ArgumentSemantic.Strong)]
        UIColor FeedbackEmailBackgroundColor { get; set; }

        // @property (nonatomic, strong) UIColor * feedbackEmailContinueNotActiveColor;
        [Export("feedbackEmailContinueNotActiveColor", ArgumentSemantic.Strong)]
        UIColor FeedbackEmailContinueNotActiveColor { get; set; }

        // @property (nonatomic, strong) UIColor * feedbackEmailContinueActiveColor;
        [Export("feedbackEmailContinueActiveColor", ArgumentSemantic.Strong)]
        UIColor FeedbackEmailContinueActiveColor { get; set; }

        // @property (nonatomic, strong) UIColor * feedbackInputTextColor;
        [Export("feedbackInputTextColor", ArgumentSemantic.Strong)]
        UIColor FeedbackInputTextColor { get; set; }

        // @property (nonatomic, strong) UIColor * feedbackCloseButtonColor;
        [Export("feedbackCloseButtonColor", ArgumentSemantic.Strong)]
        UIColor FeedbackCloseButtonColor { get; set; }

        // @property (nonatomic, strong) UIColor * feedbackNavigationBarColor;
        [Export("feedbackNavigationBarColor", ArgumentSemantic.Strong)]
        UIColor FeedbackNavigationBarColor { get; set; }

        // @property (readonly, nonatomic, strong) UIColor * mainBugseeColor;
        [Export("mainBugseeColor", ArgumentSemantic.Strong)]
        UIColor MainBugseeColor { get; }

        // @property (readonly, nonatomic, strong) UIColor * lowBugColor;
        [Export("lowBugColor", ArgumentSemantic.Strong)]
        UIColor LowBugColor { get; }

        // @property (readonly, nonatomic, strong) UIColor * mediumBugColor;
        [Export("mediumBugColor", ArgumentSemantic.Strong)]
        UIColor MediumBugColor { get; }

        // @property (readonly, nonatomic, strong) UIColor * dotSelectorColor;
        [Export("dotSelectorColor", ArgumentSemantic.Strong)]
        UIColor DotSelectorColor { get; }
    }

    // @interface BugseeExceptionLoggingOptions : NSObject
    [Internal]
    [BaseType(typeof(NSObject))]
    internal interface BugseeExceptionLoggingOptions
    {
        [Export("includeVideo")]
        bool IncludeVideo { get; set; }

        [NullAllowed, Export("labels", ArgumentSemantic.Strong)]
        string[] Labels { get; set; }

        [NullAllowed, Export("mergingRules", ArgumentSemantic.Strong)]
        NSDictionary MergingRules { get; set; }
    }

    // @protocol BugseeDelegate <NSObject>
    [Internal]
    [Protocol, Model]
    [BaseType(typeof(NSObject))]
    internal interface BugseeDelegate
    {
        // @optional -(void)bugseeFilterNetworkEvent:(BugseeNetworkEvent * _Nonnull)event completionHandler:(BugseeNetworkFilterDecisionBlock _Nonnull)decisionBlock;
        [Export("bugseeFilterNetworkEvent:completionHandler:")]
        void BugseeFilterNetworkEvent(BugseeNetworkEvent @event, BugseeNetworkFilterDecisionBlock decisionBlock);

        // @optional -(NSArray<BugseeAttachment *> * _Nonnull)bugseeAttachmentsForReport:(BugseeReport * _Nonnull)report;
        [Export("bugseeAttachmentsForReport:")]
        BugseeAttachment[] BugseeAttachmentsForReport(BugseeReport report);

        // @optional -(void)bugsee:(Bugsee * _Nonnull)bugsee didReceiveNewFeedback:(NSArray<NSString *> * _Nonnull)messages;
        [Export("bugsee:didReceiveNewFeedback:")]
        void BugseeNewFeedbackMessages(IntPtr bugseePtr, string[] messages);

        // @optional -(void) bugseeFilterLog:(nonnull BugseeLogEvent *) log completionHandler:(nonnull BugseeLogFilterDecisionBlock)decisionBlock;
        [Export("bugseeFilterLog:completionHandler:")]
        void BugseeFilterLogEvent(BugseeLogEvent @event, BugseeLogFilterDecisionBlock decisionBlock);

        // -(void) bugseeLifecycleEvent:(BugseeLifecycleEventType)eventType;
        [Export("bugseeLifecycleEvent:")]
        void OnLifecycleEvent(BugseeLifecycleEventType eventType);
    }

    // @interface BugseeOptions : NSObject<NSCoding>
    [Internal]
    [BaseType(typeof(NSObject), Name = "BugseeOptions")]
    internal interface BugseeOptions
    {
        // + (nullable BugseeOptions *)optionsFrom:(NSDictionary *_Nullable)options;
        [Static]
        [return: NullAllowed]
        [Export("optionsFrom:")]
        BugseeOptions OptionsFrom([NullAllowed] NSDictionary options);
    }

    // @interface Bugsee : NSObject
    [Internal]
    [BaseType(typeof(NSObject), Name = "Bugsee")]
    [DisableDefaultCtor]
    internal partial interface Bugsee
    {
        [Wrap("WeakDelegate")]
        [NullAllowed]
        NSObject Delegate { get; set; }

        // @property (nonatomic, weak) id _Nullable delegate;
        [NullAllowed, Export("delegate", ArgumentSemantic.Weak)]
        NSObject WeakDelegate { get; set; }

        // @property (readonly, assign, nonatomic) BOOL launched;
        [Static]
        [Export("launched")]
        bool Launched { get; }

        // +(Bugsee * _Nullable)sharedInstance;
        [Static]
        [NullAllowed, Export("sharedInstance")]
        // [Verify(MethodToProperty)]
        Bugsee SharedInstance { get; }

        // +(Bugsee * _Nullable)launchWithToken:(NSString * _Nonnull)appToken;
        [Static]
        [Export("launchWithToken:")]
        [return: NullAllowed]
        Bugsee LaunchWithToken(string appToken);

        // +(Bugsee * _Nullable)launchWithToken:(NSString * _Nonnull)appToken andOptions:(NSDictionary * _Nonnull)options;
        [Static]
        [Export("launchWithToken:andOptions:")]
        [return: NullAllowed]
        Bugsee LaunchWithToken(string appToken, [NullAllowed] NSDictionary options);

        // + (Bugsee *)launchWithToken:(NSString *)appToken options:(BugseeOptions*)options started:(BugseeStartedBlock)started
        //[Static]
        //[Export("launchWithToken:andOptions:started:")]
        //[return: NullAllowed]
        //Bugsee LaunchWithToken(string appToken, NSDictionary options, [BlockCallback] BugseeStartedBlockHandler completionCallback);

        [Static]
        [Export("relaunchWithDictionaryOptions:")]
        void RelaunchInternal([NullAllowed] NSDictionary options);

        [Static]
        [Export("stop:")]
        void StopInternal([BlockCallback][NullAllowed] BugseeStopBlockHandler stopCallback);

        // + (void)deleteCollectedDataOnDevice:(void (^ _Nullable)(BOOL success))completion;
        [Static]
        [Export("deleteCollectedDataOnDevice:")]
        void DeleteCollectedDataOnDevice([BlockCallback][NullAllowed] BugseeDataDeletionBlockHandler deletionCallback);

        // +(void)showReportController;
        [Static]
        [Export("showReportController")]
        void ShowReportController();

        // +(void)showReportControllerWithSummary:(NSString * _Nonnull)summ description:(NSString * _Nonnull)descr severity:(BugseeSeverityLevel)level;
        [Static]
        [Export("showReportControllerWithSummary:description:severity:")]
        void ShowReportControllerWithSummary(string summ, string descr, BugseeSeverityLevel level);

        // +(void)pause;
        [Static]
        [Export("pause")]
        void Pause();

        // +(void)resume;
        [Static]
        [Export("resume")]
        void Resume();

        // +(void)traceKey:(NSString * _Nonnull)traceKey withValue:(id _Nonnull)value;
        [Static]
        [Export("traceKey:withValue:")]
        void TraceKey(string traceKey, NSObject value);

        // +(void)registerEvent:(NSString * _Nonnull)eventName;
        [Static]
        [Export("registerEvent:")]
        void RegisterEvent(string eventName);

        // +(void)registerEvent:(NSString * _Nonnull)eventName withParams:(NSDictionary * _Nonnull)params;
        [Static]
        [Export("registerEvent:withParams:")]
        void RegisterEvent(string eventName, NSDictionary @params);

        // +(void)tracePropertyOfObject:(NSObject * _Nonnull)object forKey:(NSString * _Nonnull)key;
        [Static]
        [Export("tracePropertyOfObject:forKey:")]
        void TracePropertyOfObject(NSObject @object, string key);

        // +(void)tracePropertyOfObject:(NSObject * _Nonnull)object forKey:(NSString * _Nonnull)key withName:(NSString * _Nonnull)name;
        [Static]
        [Export("tracePropertyOfObject:forKey:withName:")]
        void TracePropertyOfObject(NSObject @object, string key, string name);

        // +(void)stopTracePropertyOfObject:(NSObject * _Nonnull)object forKey:(NSString * _Nonnull)key;
        [Static]
        [Export("stopTracePropertyOfObject:forKey:")]
        void StopTracePropertyOfObject(NSObject @object, string key);

        // +(void)uploadWithSummary:(NSString * _Nonnull)summary description:(NSString * _Nonnull)descr severity:(BugseeSeverityLevel)severity;
        [Static]
        [Export("uploadWithSummary:description:severity:")]
        void UploadWithSummary(string summary, string descr, BugseeSeverityLevel severity);

        [Static]
        [Export("createReportWithCompletion:")]
        void CreateReport([BlockCallback][NullAllowed] BugseeReportCreationHandler completionCallback);

        [Static]
        [Export("uploadReport:")]
        void UploadReport(BugseeExtendedReport report);

        // +(void)logError:(NSError * _Nonnull)error;
        [Static]
        [Export("logError:")]
        void LogError(NSError error);

        // + (void)logException:(nonnull NSException *)exception options:(BugseeExceptionLoggingOptions *_Nullable)loggingOptions;
        [Static]
        [Export("logException:options:completion:")]
        void LogException(NSException exception, [NullAllowed] BugseeExceptionLoggingOptions options, [BlockCallback][NullAllowed] BugseeLogExceptionBlockHandler completionCallback);

        // + (void) logException:(NSString *)name reason:(NSString*)reason options:(BugseeExceptionLoggingOptions *_Nullable)loggingOptions;
        [Static]
        [Export("logException:reason:options:completion:")]
        void LogException(string name, string reason, [NullAllowed] BugseeExceptionLoggingOptions options, [BlockCallback][NullAllowed] BugseeLogExceptionBlockHandler completionCallback);

        //+ (void)logUnhandledException:(nonnull NSException *)exception completion:(BugseeExceptionLoggingCompletionBlock _Nullable)completion;
        [Static]
        [Export("logUnhandledException:completion:")]
        void LogUnhandledException(NSException exception, [BlockCallback][NullAllowed] BugseeLogExceptionBlockHandler completionCallback);

        //+ (void)logUnhandledException:(nonnull NSString *)name reason:(nonnull NSString *)reason completion:(BugseeExceptionLoggingCompletionBlock _Nullable)completion;
        [Static]
        [Export("logUnhandledException:reason:completion:")]
        void LogUnhandledException(string name, string reason, [BlockCallback][NullAllowed] BugseeLogExceptionBlockHandler completionCallback);

        // +(void)logAssert:(NSString * _Nonnull)description withLocation:(NSString * _Nonnull)location;
        [Static]
        [Export("logAssert:withLocation:")]
        void LogAssert(string description, string location);

        // +(void)log:(NSString * _Nonnull)message;
        [Static]
        [Export("log:")]
        void Log(string message);

        // +(void)log:(NSString * _Nonnull)message level:(BugseeLogLevel)level;
        [Static]
        [Export("log:level:")]
        void Log(string message, BugseeLogLevel level);

        // +(void)log:(NSString * _Nonnull)message level:(BugseeLogLevel)level timestamp:(int64_t)timestamp;
        [Static]
        [Export("log:level:timestamp:")]
        void Log(string message, BugseeLogLevel level, long timestamp);

        // +(void)logEx:(NSDictionary * _Nonnull)entry;
        [Static]
        [Export("logEx:")]
        void LogEx(NSDictionary entry);

        // +(void)showFeedbackController;
        [Static]
        [Export("showFeedbackController")]
        void ShowFeedbackController();

        // +(void)setNetworkEventFilter:(BugseeNetworkEventFilterBlock _Nonnull)filterBlock;
        [Static]
        [Export("setNetworkEventFilter:")]
        void SetNetworkEventFilter(BugseeNetworkEventFilterBlock filterBlock);

        // + (void) registerNetworkEvent:(nonnull BugseeNetworkEvent *)event;
        [Static]
        [Export("registerNetworkEvent:")]
        void RegisterNetworkEvent(BugseeNetworkEvent netEvent);

        // +(void)registerNetworkEvent:(BugseeNetworkEvent *)event needsToBeFiltered:(BOOL) needsToBeFiltered
        [Static]
        [Export("registerNetworkEvent:needsToBeFiltered:")]
        void RegisterNetworkEvent(BugseeNetworkEvent netEvent, bool needsToBeFiltered);

        // +(void)setDefaultFeedbackGreeting:(NSString * _Nonnull)greeting;
        [Static]
        [Export("setDefaultFeedbackGreeting:")]
        void SetDefaultFeedbackGreeting(string greeting);

        // +(void)removeNetworkEventFilter;
        [Static]
        [Export("removeNetworkEventFilter")]
        void RemoveNetworkEventFilter();

        // +(NSString * _Nonnull)accessToken;
        [Static]
        [Export("accessToken")]
        // [Verify(MethodToProperty)]
        string AccessToken { get; }

        // +(BOOL)setEmail:(NSString * _Nonnull)email;
        [Static]
        [Export("setEmail:")]
        bool SetEmail(string email);

        // +(NSString * _Nullable)getEmail;
        [Static]
        [Export("getEmail")]
        string GetEmail();

        // +(BOOL)clearEmail;
        [Static]
        [Export("clearEmail")]
        bool ClearEmail();

        // +(void)setView:(UIView * _Nonnull)view asHidden:(BOOL)isHidden;
        [Static]
        [Export("setView:asHidden:")]
        void SetView(UIView view, bool isHidden);

        // +(BOOL)isViewHidden:(UIView * _Nonnull)view;
        [Static]
        [Export("isViewHidden:")]
        bool IsViewHidden(UIView view);

        // +(void)setDefaultCrashPriority:(BugseeSeverityLevel)level;
        [Static]
        [Export("setDefaultCrashPriority:")]
        void SetDefaultCrashPriority(BugseeSeverityLevel level);

        // +(void)setDefaultBugPriority:(BugseeSeverityLevel)level;
        [Static]
        [Export("setDefaultBugPriority:")]
        void SetDefaultBugPriority(BugseeSeverityLevel level);

        // + (BOOL) setAttribute:(NSString*_Nonnull)key withValue:(id _Nonnull )value NS_SWIFT_NAME(setAttribute(_:value:))
        [Static]
        [Export("setAttribute:withValue:")]
        bool SetAttribute(string name, IntPtr value);

        // + (id _Nullable ) getAttribute:(NSString*_Nonnull)key NS_SWIFT_NAME(getAttribute(_:));
        [Static]
        [Export("getAttribute:")]
        IntPtr GetAttribute(string key);

        // + (BOOL) clearAttribute:(NSString*_Nonnull)key NS_SWIFT_NAME(clearAttribute(_:));
        [Static]
        [Export("clearAttribute:")]
        bool ClearAttribute(string key);

        // + (BOOL) clearAllAttributes NS_SWIFT_NAME(clearAllAttribute());
        [Static]
        [Export("clearAllAttributes")]
        bool ClearAllAttributes();

        // + (BOOL) addSecureRect:(CGRect)rect;
        [Static]
        [Export("addSecureRect:")]
        bool AddSecureRect(CoreGraphics.CGRect rect);

        // + (BOOL) removeSecureRect:(CGRect)rect;
        [Static]
        [Export("removeSecureRect:")]
        bool RemoveSecureRect(CoreGraphics.CGRect rect);

        // + (NSArray * _Nullable) getAllSecureRects;
        [Static]
        [Export("getAllSecureRects")]
        [return: NullAllowed]
        NSArray GetAllSecureRects();

        // + (void) removeAllSecureRects;
        [Static]
        [Export("removeAllSecureRects")]
        void RemoveAllSecureRects();

        // +(void)hideKeyboard:(BOOL)isHidden;
        [Static]
        [Export("hideKeyboard:")]
        void HideKeyboard(bool isHidden);

        // + (void) captureViewHierarchy;
        [Static]
        [Export("captureViewHierarchy")]
        void CaptureViewHierarchy();

        // +(BugseeTheme * _Nonnull)appearance;
        [Static]
        [Export("appearance")]
        BugseeTheme Appearance { get; }
    }
}

