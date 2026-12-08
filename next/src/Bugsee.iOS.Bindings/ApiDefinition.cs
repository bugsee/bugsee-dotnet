// Binding contract for the Bugsee iOS SDK 7.2.0, ONLY what the next-generation .NET SDK needs.
// The list, with a justification per type and what is deliberately left out, is
// docs/binding-surface.md; a test keeps the two in step. Everything is [Internal]: the customer API
// is the Bugsee assembly (InternalsVisibleTo), never these types.
//
// Two groups:
//   GLUE   - BGSNetBridge / BGSNetWrapperDelegate: hand-written Objective-C in glue/, ours.
//   SDK    - types the pinned SDK declares: public headers, plus the SPI contract (BugseeSPI.h,
//            module Bugsee.SPI) for the wrapper's own exchange. Selectors are checked against the
//            headers by the tests (native-surface.json).
using System;
using CoreGraphics;
using Foundation;
using ObjCRuntime;
using UIKit;

namespace BugseePlugin.Bindings.iOS;

// ---------------------------------------------------------------------------------- blocks
[Internal] delegate void BGSNetStartedHandler (bool success);
[Internal] delegate void BGSNetCompletionHandler ();
[Internal] delegate void BGSNetDeleteHandler (bool success);
[Internal] delegate void BGSNetDataReplyHandler ([NullAllowed] string data);
[Internal] delegate void BGSNetReportDoneHandler ();
[Internal] delegate void BugseeLogFilterDecision ([NullAllowed] BugseeLogEvent logEvent);
[Internal] delegate void BugseeLogFilter (BugseeLogEvent logEvent, [BlockCallback] BugseeLogFilterDecision decision);
[Internal] delegate void BugseeNetworkFilterDecision ([NullAllowed] BugseeNetworkEvent networkEvent);
[Internal] delegate void BugseeNetworkFilter (BugseeNetworkEvent networkEvent, [BlockCallback] BugseeNetworkFilterDecision decision);
[Internal] delegate void BugseeBreadcrumbFilterDecision ([NullAllowed] IBGSBreadcrumb breadcrumb);
[Internal] delegate void BugseeBreadcrumbFilter (IBGSBreadcrumb breadcrumb, [BlockCallback] BugseeBreadcrumbFilterDecision decision);
[Internal] delegate void BugseeExtendedReportHandler ([NullAllowed] BugseeExtendedReport report);

// bgen generates the I<Protocol> interfaces itself, but this file is compiled first and refers to them,
// so each used one needs an empty forward declaration (a test checks used-vs-declared).
interface IBGSBreadcrumb {}
interface IBGSSpan {}
interface IBGSTransaction {}
interface IBGSBugseeExchangeFactory {}
interface IBugseeNetworkSanitizer {}

// ==================================================================================== GLUE

/// <summary>Implemented by managed code; called by the glue's BGSBugseeWrapper. All optional.</summary>
[Internal]
[Protocol, Model]
[BaseType (typeof (NSObject))]
interface BGSNetWrapperDelegate
{
	[Export ("lifecycleEvent:data:")]
	void LifecycleEvent (string name, [NullAllowed] NSObject data);

	[Export ("requestDataWithType:reply:")]
	void RequestData (string dataType, [BlockCallback] BGSNetDataReplyHandler reply);

	[return: NullAllowed]
	[Export ("secureRectanglesForDisplay:")]
	NSObject SecureRectangles (nint display);

	[Export ("beforeReportCreated:completion:")]
	void BeforeReportCreated (BGSReportContract report, [BlockCallback] BGSNetReportDoneHandler completion);

	[Export ("afterReportCreated:completion:")]
	void AfterReportCreated (BGSReportContract report, [BlockCallback] BGSNetReportDoneHandler completion);
}

/// <summary>The glue: registration, launch helper, main-thread hop. Static members only.</summary>
[Internal]
[BaseType (typeof (NSObject), Name = "BGSNetBridge")]
interface BGSNetBridge
{
	[Static]
	[Export ("wrapperType")]
	string WrapperType { get; }

	[Static]
	[Export ("wrapperVersion")]
	string WrapperVersion { get; }

	[Static]
	[Export ("ensureRegistered")]
	void EnsureRegistered ();

	[Static]
	[Export ("setDelegate:")]
	void SetDelegate ([NullAllowed] BGSNetWrapperDelegate wrapperDelegate);

	[Static]
	[return: NullAllowed]
	[Export ("channel")]
	BGSWrapperChannel GetChannel ();

	[Static]
	[Export ("refineIdentityWithBuild:context:")]
	void RefineIdentity ([NullAllowed] string build, [NullAllowed] NSDictionary<NSString, NSObject> context);

	[Static]
	[Export ("launchWithToken:options:crashSignals:started:")]
	void Launch (string token, [NullAllowed] NSDictionary<NSString, NSObject> options, [NullAllowed] NSNumber crashSignals, [NullAllowed] BGSNetStartedHandler started);

	[Static]
	[Export ("launchOptionsFromOptions:crashSignals:")]
	NSDictionary<NSString, NSObject> LaunchOptions ([NullAllowed] NSDictionary<NSString, NSObject> options, [NullAllowed] NSNumber crashSignals);

	[Static]
	[Export ("stop:")]
	void Stop ([NullAllowed] BGSNetCompletionHandler completion);

	// Same option assembly as Launch (wrapper_info, explicit crash signals), SDK call on main. Optional for the facade: the plan's
	// default is managed stop + launch (open question 5); this keeps the native join/cancel semantics available.
	[Static]
	[Export ("relaunchWithOptions:crashSignals:started:")]
	void Relaunch ([NullAllowed] NSDictionary<NSString, NSObject> options, [NullAllowed] NSNumber crashSignals, [NullAllowed] BGSNetStartedHandler started);

	[Static]
	[Export ("showReportDialogWithSummary:description:severity:labels:")]
	void ShowReportDialog ([NullAllowed] string summary, [NullAllowed] string description, BugseeSeverityLevel severity, [NullAllowed] string[] labels);

	[Static]
	[Export ("deleteCollectedDataIncludingIntermediate:includingBundles:completion:")]
	void DeleteCollectedData (bool includingIntermediate, bool includingBundles, [NullAllowed] BGSNetDeleteHandler completion);

	// ---- facade additions, commit group 2. UIKit-touching public calls: inline on main, asynchronous hop otherwise.
	[Static]
	[Export ("captureViewHierarchy")]
	void CaptureViewHierarchy ();

	[Static]
	[Export ("addSecureView:")]
	void AddSecureView (UIView view);

	[Static]
	[Export ("removeSecureView:")]
	void RemoveSecureView (UIView view);

	[Static]
	[Export ("addSecureWebView:")]
	void AddSecureWebView ([NullAllowed] NSObject webView);

	// Appearance by property name (BugseeTheme report* / feedback*; the names are in native-surface.json "theme").
	// A SYNCHRONOUS hop: inline on main, otherwise queued to main with a bounded wait. false = rejected name or not
	// applied within the bound (the value may still land later).
	[Static]
	[Export ("setAppearanceValue:forName:")]
	bool SetAppearanceValue ([NullAllowed] NSObject value, string name);

	[Static]
	[return: NullAllowed]
	[Export ("appearanceValueForName:")]
	NSObject GetAppearanceValue (string name);

	// iOS 7.2.0 +[Bugsee reportHandlerCompletionAwaited] (BugseeSPI.h), through the glue: read synchronously inside the report hook.
	[Static]
	[Export ("reportHandlerCompletionAwaited")]
	bool ReportHandlerCompletionAwaited { get; }

	[Static]
	[Export ("mainSyncTimeoutSeconds")]
	double MainSyncTimeoutSeconds { get; set; }
}

// ==================================================================================== SDK: SPI

/// <summary>BugseeSPI.h. The wrapper channel the SDK hands the glue. SDK-implemented; managed code only calls it.</summary>
[Internal]
[Protocol (Name = "BGSWrapperChannel")]
[BaseType (typeof (NSObject))]
interface BGSWrapperChannel
{
	[Abstract]
	[Export ("logWithTag:message:level:source:timestamp:")]
	void Log ([NullAllowed] string tag, [NullAllowed] string message, BugseeLogLevel level, BGSLogEventSource source, long timestampMs);

	[Abstract]
	[Export ("currentTimeMillis")]
	long CurrentTimeMillis ();

	[Abstract]
	[Export ("addNetworkEvent:requiresFiltering:")]
	void AddNetworkEvent ([NullAllowed] BugseeNetworkEvent networkEvent, bool requiresFiltering);

	[Abstract]
	[Export ("addBreadcrumb:requiresFiltering:")]
	void AddBreadcrumb ([NullAllowed] IBGSBreadcrumb breadcrumb, bool requiresFiltering);
}

/// <summary>BugseeSPI.h. A report as the wrapper's report handler sees it (the "proxy" target, workbook 8.3).</summary>
[Internal]
[Protocol (Name = "BGSReportContract")]
[BaseType (typeof (NSObject))]
interface BGSReportContract
{
	[Abstract]
	[Export ("reportId")]
	string ReportId { get; }

	[Abstract]
	[Export ("type")]
	string Type { get; }

	[Abstract]
	[NullAllowed, Export ("summary")]
	string Summary { get; set; }

	[Abstract]
	[NullAllowed, Export ("reportDescription")]
	string ReportDescription { get; set; }

	[Abstract]
	[NullAllowed, Export ("email")]
	string Email { get; set; }

	// iOS reads 0 for "never set" on a report rebuilt from disk; the setter ignores 0 and out-of-range (8.4.1, 8.4.2).
	[Abstract]
	[Export ("severity")]
	BugseeSeverityLevel Severity { get; set; }

	[Abstract]
	[Export ("attributes", ArgumentSemantic.Strong)]
	NSMutableDictionary<NSString, NSObject> Attributes { get; }

	[Abstract]
	[return: NullAllowed]
	[Export ("attributeForName:")]
	NSObject GetAttribute (string name);

	[Abstract]
	[Export ("setAttribute:forName:")]
	void SetAttribute ([NullAllowed] NSObject value, string name);

	[Abstract]
	[Export ("removeAttributeForName:")]
	void RemoveAttribute (string name);

	[Abstract]
	[Export ("clearAllAttributes")]
	void ClearAllAttributes ();

	[Abstract]
	[Export ("labels", ArgumentSemantic.Strong)]
	NSMutableArray<NSString> Labels { get; }

	[Abstract]
	[Export ("addLabel:")]
	void AddLabel (string label);

	[Abstract]
	[Export ("clearLabels")]
	void ClearLabels ();

	// Atomic "set labels" (workbook 8.4.5); iOS has no setLabels:.
	[Abstract]
	[Export ("replaceLabels:")]
	void ReplaceLabels (string[] labels);

	[Abstract]
	[Export ("attachments", ArgumentSemantic.Strong)]
	NSMutableArray<NSObject> Attachments { get; }

	[Abstract]
	[return: NullAllowed]
	[Export ("addAttachmentWithFilePath:name:mimeType:move:")]
	BGSAttachmentContract AddAttachment (string filePath, string name, [NullAllowed] string mimeType, bool move);

	[Abstract]
	[return: NullAllowed]
	[Export ("addAttachmentWithData:name:mimeType:")]
	BGSAttachmentContract AddAttachment (NSData data, string name, [NullAllowed] string mimeType);

	[Abstract]
	[Export ("clearAttachments")]
	void ClearAttachments ();
}

/// <summary>BugseeSPI.h. An attachment of a report, read-only here.</summary>
[Internal]
[Protocol (Name = "BGSAttachmentContract")]
[BaseType (typeof (NSObject))]
interface BGSAttachmentContract
{
	[Abstract]
	[NullAllowed, Export ("name")]
	string Name { get; }

	[Abstract]
	[NullAllowed, Export ("mimeType")]
	string MimeType { get; }

	[Abstract]
	[NullAllowed, Export ("fileName")]
	string FileName { get; }

	[Abstract]
	[NullAllowed, Export ("filePath")]
	string FilePath { get; }
}

// ==================================================================================== SDK: BugseeExchange.h (public)

[Internal]
[Protocol (Name = "BGSEvent")]
[BaseType (typeof (NSObject))]
interface BGSEvent
{
	// NSTimeInterval, but the SDK stores EPOCH MILLISECONDS here (ios-sync-report 5.5).
	[Abstract]
	[Export ("timestamp")]
	double Timestamp { get; }
}

[Internal]
[Protocol (Name = "BGSBreadcrumb")]
[BaseType (typeof (NSObject))]
interface BGSBreadcrumb : BGSEvent
{
	[Abstract]
	[Export ("category")]
	string Category { get; set; }

	[Abstract]
	[Export ("level")]
	nint Level { get; set; }

	[Abstract]
	[Export ("message")]
	string Message { get; set; }

	[Abstract]
	[Export ("type")]
	string Type { get; set; }

	[Abstract]
	[NullAllowed, Export ("data", ArgumentSemantic.Copy)]
	NSDictionary<NSString, NSObject> Data { get; set; }

	[Abstract]
	[Export ("setDataValue:forKey:")]
	void SetDataValue ([NullAllowed] NSObject value, string key);
}

/// <summary>Only the breadcrumb factory methods. createNetworkEvent... is deliberately NOT bound: it returns nil in 7.2.0.</summary>
[Internal]
[Protocol (Name = "BGSBugseeExchangeFactory")]
[BaseType (typeof (NSObject))]
interface BGSBugseeExchangeFactory
{
	[Abstract]
	[Export ("createBreadcrumb")]
	IBGSBreadcrumb CreateBreadcrumb ();

	[Abstract]
	[Export ("createBreadcrumbWithTimestamp:category:level:message:type:data:")]
	IBGSBreadcrumb CreateBreadcrumb (double timestamp, string category, nint level, string message, string type, [NullAllowed] NSDictionary<NSString, NSObject> data);
}

// ==================================================================================== SDK: public headers

/// <summary>BGSSpan.h. A span as the SDK hands it out (transactions are spans). Facade J1, commit group 2.</summary>
[Internal]
[Protocol (Name = "BGSSpan")]
[BaseType (typeof (NSObject))]
interface BGSSpan
{
	[Abstract]
	[Export ("setName:")]
	IBGSSpan SetName (string name);

	[Abstract]
	[Export ("setSpanDescription:")]
	IBGSSpan SetDescription ([NullAllowed] string description);

	[Abstract]
	[Export ("setAttribute:value:")]
	IBGSSpan SetAttribute (string key, NSObject value);

	[Abstract]
	[Export ("setStatus:")]
	IBGSSpan SetStatus (BGSSpanStatus status);

	[Abstract]
	[Export ("startChildSpanWithOperation:")]
	IBGSSpan StartChildSpan (string operation);

	[Abstract]
	[Export ("startChildSpanWithOperation:description:")]
	IBGSSpan StartChildSpan (string operation, [NullAllowed] string description);

	[Abstract]
	[Export ("spanId")]
	string SpanId { get; }

	[Abstract]
	[Export ("traceId")]
	string TraceId { get; }

	[Abstract]
	[Export ("status")]
	BGSSpanStatus Status { get; }

	[Abstract]
	[Export ("operation")]
	string Operation { get; }

	[Abstract]
	[NullAllowed, Export ("spanDescription")]
	string SpanDescription { get; }

	[Abstract]
	[Export ("attributes")]
	NSDictionary<NSString, NSObject> Attributes { get; }

	// property "finished" with getter=isFinished: bound as a method so the selector is the header's.
	[Abstract]
	[Export ("isFinished")]
	bool IsFinished ();

	[Abstract]
	[Export ("finish")]
	void Finish ();

	[Abstract]
	[Export ("finishWithStatus:")]
	void Finish (BGSSpanStatus status);
}

/// <summary>BGSTransaction.h. The root span of a trace.</summary>
[Internal]
[Protocol (Name = "BGSTransaction")]
[BaseType (typeof (NSObject))]
interface BGSTransaction : BGSSpan
{
	[Abstract]
	[Export ("name")]
	string Name { get; }

	[Abstract]
	[Export ("isSampled")]
	bool IsSampled ();
}

/// <summary>BugseeNetworkEvent.h. Built by the wrapper for the channel; handed to a user network filter.</summary>
[Internal]
[BaseType (typeof (NSObject), Name = "BugseeNetworkEvent")]
interface BugseeNetworkEvent
{
	[Static]
	[Export ("eventWithID:HTTPmethod:type:bugseeEventType:url:redirectedUrl:body:error:headers:noBodyReason:dataSize:responseCode:")]
	BugseeNetworkEvent Create (string id, [NullAllowed] string method, BugseeNetworkType networkType, [NullAllowed] string eventType, [NullAllowed] string url, [NullAllowed] string redirectedUrl, [NullAllowed] NSData body, [NullAllowed] NSDictionary error, [NullAllowed] NSDictionary headers, [NullAllowed] string noBodyReason, long dataSize, nint responseCode);

	[NullAllowed, Export ("ID", ArgumentSemantic.Strong)]
	string Id { get; set; }

	[Export ("type", ArgumentSemantic.Assign)]
	BugseeNetworkType Type { get; set; }

	[NullAllowed, Export ("url", ArgumentSemantic.Strong)]
	string Url { get; set; }

	[NullAllowed, Export ("redirectedFromURL", ArgumentSemantic.Strong)]
	string RedirectedFromUrl { get; set; }

	[NullAllowed, Export ("mechanism", ArgumentSemantic.Strong)]
	string Mechanism { get; set; }

	[NullAllowed, Export ("body", ArgumentSemantic.Strong)]
	NSData Body { get; set; }

	[NullAllowed, Export ("error", ArgumentSemantic.Strong)]
	NSDictionary Error { get; set; }

	[NullAllowed, Export ("headers", ArgumentSemantic.Strong)]
	NSDictionary Headers { get; set; }

	[NullAllowed, Export ("method", ArgumentSemantic.Strong)]
	string Method { get; set; }

	[NullAllowed, Export ("noBodyReason", ArgumentSemantic.Strong)]
	string NoBodyReason { get; set; }

	[Export ("dataSize", ArgumentSemantic.Assign)]
	long DataSize { get; set; }

	[Export ("bugseeNetworkEventType", ArgumentSemantic.Strong)]
	string BugseeNetworkEventType { get; set; }

	[Export ("responseCode", ArgumentSemantic.Assign)]
	nint ResponseCode { get; set; }

	// "override" is a C# keyword. NSTimeInterval below holds epoch milliseconds.
	[Export ("override", ArgumentSemantic.Assign)]
	bool IsOverride { get; set; }

	[Export ("timestamp", ArgumentSemantic.Assign)]
	double Timestamp { get; set; }
}

/// <summary>BugseeNetworkEvent.h. Needed so a user network filter can keep the SDK's built-in redaction (a filter turns it off).</summary>
[Internal]
[Protocol (Name = "BugseeNetworkSanitizer")]
[BaseType (typeof (NSObject))]
interface BugseeNetworkSanitizer
{
	[Abstract]
	[Export ("sanitize:")]
	void Sanitize (BugseeNetworkEvent networkEvent);
}

/// <summary>BugseeLogEvent.h. Handed to a user log filter.</summary>
[Internal]
[BaseType (typeof (NSObject), Name = "BugseeLogEvent")]
interface BugseeLogEvent
{
	[Export ("text", ArgumentSemantic.Strong)]
	string Text { get; set; }

	[Export ("timestamp")]
	double Timestamp { get; }

	[Export ("level", ArgumentSemantic.Assign)]
	BugseeLogLevel Level { get; set; }

	[Export ("subsystem", ArgumentSemantic.Strong)]
	string Subsystem { get; set; }

	[Export ("category", ArgumentSemantic.Strong)]
	string Category { get; set; }
}

/// <summary>BugseeAttachment.h. For the customer's createReport / upload flow.</summary>
[Internal]
[BaseType (typeof (NSObject), Name = "BugseeAttachment")]
interface BugseeAttachment
{
	[Static]
	[return: NullAllowed]
	[Export ("attachmentWithName:filename:data:")]
	BugseeAttachment Create (string name, string filename, NSData data);

	[Export ("name", ArgumentSemantic.Strong)]
	string Name { get; set; }

	[Export ("filename", ArgumentSemantic.Strong)]
	string Filename { get; set; }

	[Export ("data", ArgumentSemantic.Strong)]
	NSData Data { get; set; }
}

/// <summary>BugseeExtendedReport.h. What createReport hands back; the customer edits it and uploads it.</summary>
[Internal]
[BaseType (typeof (NSObject), Name = "BugseeExtendedReport")]
interface BugseeExtendedReport
{
	[NullAllowed, Export ("summary", ArgumentSemantic.Strong)]
	string Summary { get; }

	[NullAllowed, Export ("reportDescription", ArgumentSemantic.Strong)]
	string ReportDescription { get; }

	[NullAllowed, Export ("labels", ArgumentSemantic.Strong)]
	string[] Labels { get; set; }

	[Export ("attributes", ArgumentSemantic.Strong)]
	NSDictionary Attributes { get; }

	[Export ("severity", ArgumentSemantic.Assign)]
	BugseeSeverityLevel Severity { get; }

	[Export ("setSummary:")]
	void SetSummary ([NullAllowed] string summary);

	[Export ("setDescription:")]
	void SetDescription ([NullAllowed] string description);

	[Export ("setAttribute:withValue:")]
	void SetAttribute (string key, NSObject value);

	[Export ("clearAttribute:")]
	void ClearAttribute (string key);

	[Export ("clearAllAttributes")]
	void ClearAllAttributes ();

	[Export ("setAttachment:")]
	void SetAttachment (BugseeAttachment attachment);

	[Export ("clearAllAttachments")]
	void ClearAllAttachments ();

	[Export ("setSeverity:")]
	void SetSeverity (BugseeSeverityLevel severity);
}

/// <summary>Bugsee.h. The public API the customer facade forwards to. Launch, stop, showReportDialog and
/// deleteCollectedDataOnDevice are NOT here: they go through BGSNetBridge so the main-thread hop cannot be skipped.</summary>
[Internal]
[BaseType (typeof (NSObject), Name = "Bugsee")]
interface BugseeNative
{
	// ---- user and attributes
	[Static]
	[Export ("setUserIdentifier:")]
	void SetUserIdentifier ([NullAllowed] string userIdentifier);

	[Static]
	[return: NullAllowed]
	[Export ("getUserIdentifier")]
	string GetUserIdentifier ();

	[Static]
	[Export ("clearUserIdentifier")]
	void ClearUserIdentifier ();

	// The return value says "accepted" only; verify by reading back (workbook 3.5).
	[Static]
	[Export ("setAttribute:withValue:")]
	bool SetAttribute (string key, NSObject value);

	[Static]
	[return: NullAllowed]
	[Export ("getAttribute:")]
	NSObject GetAttribute (string key);

	[Static]
	[Export ("clearAttribute:")]
	bool ClearAttribute (string key);

	[Static]
	[Export ("clearAllAttributes")]
	bool ClearAllAttributes ();

	[Static]
	[return: NullAllowed]
	[Export ("getAllAttributes")]
	NSDictionary<NSString, NSObject> GetAllAttributes ();

	// ---- reports
	[Static]
	[Export ("uploadWithSummary:description:severity:labels:")]
	void Upload (string summary, string description, BugseeSeverityLevel severity, [NullAllowed] string[] labels);

	[Static]
	[Export ("createReportWithCompletion:")]
	void CreateReport ([NullAllowed] BugseeExtendedReportHandler completion);

	[Static]
	[Export ("uploadReport:completion:")]
	void Upload (BugseeExtendedReport report, [NullAllowed] BGSNetCompletionHandler completion);

	// ---- the customer's own filters. Lock-only setters: no main hop (workbook 5.6.3).
	[Static]
	[Export ("setNetworkEventFilter:")]
	void SetNetworkEventFilter ([NullAllowed] BugseeNetworkFilter filter);

	[Static]
	[Export ("setLogEventFilter:")]
	void SetLogEventFilter ([NullAllowed] BugseeLogFilter filter);

	[Static]
	[Export ("setBreadcrumbFilter:")]
	void SetBreadcrumbFilter ([NullAllowed] BugseeBreadcrumbFilter filter);

	[Static]
	[Export ("defaultNetworkSanitizer")]
	IBugseeNetworkSanitizer DefaultNetworkSanitizer { get; }

	// ---- breadcrumb construction for the wrapper channel (NOT an exchange with the SDK)
	[Static]
	[Export ("getExchangeFactory")]
	IBGSBugseeExchangeFactory GetExchangeFactory ();

	// ============ facade additions, commit group 1 (facade plan section 2; docs/facade/p1-bindings.md) ============
	// Customer-facing public-API forwards. None of these is the wrapper's own traffic (that stays on the channel).

	// ---- event, trace, notify, app log, customer breadcrumb (P3: C1, C2, C3, C4, C5)
	[Static]
	[Export ("event:params:")]
	void Event (string eventName, [NullAllowed] NSDictionary parameters);

	[Static]
	[Export ("trace:value:")]
	void Trace (string traceName, NSObject value);

	[Static]
	[Export ("notifyWithTitle:")]
	void Notify (string title);

	[Static]
	[Export ("notifyWithTitle:body:")]
	void Notify (string title, [NullAllowed] string body);

	[Static]
	[Export ("notifyWithTitle:body:severity:")]
	void Notify (string title, [NullAllowed] string body, BugseeSeverityLevel severity);

	[Static]
	[Export ("notifyWithTitle:body:severity:fields:")]
	void Notify (string title, [NullAllowed] string body, BugseeSeverityLevel severity, [NullAllowed] NSDictionary<NSString, NSString> fields);

	[Static]
	[Export ("notifyWithTitle:body:severity:fields:urgent:")]
	void Notify (string title, [NullAllowed] string body, BugseeSeverityLevel severity, [NullAllowed] NSDictionary<NSString, NSString> fields, bool urgent);

	// The app's own log line: always recorded by SDK design. NOT log:level:requiresFiltering: (the wrapper's path is the channel).
	[Static]
	[Export ("log:level:")]
	void Log (string message, BugseeLogLevel level);

	[Static]
	[Export ("addBreadcrumb:")]
	void AddBreadcrumb ([NullAllowed] IBGSBreadcrumb breadcrumb);

	// ---- exceptions (P5: F1, F2). The managed carrier is name "DotnetManagedException" with the JSON document as reason.
	// The completion is called on simulators too (nothing is filed there).
	[Static]
	[Export ("logException:reason:domain:skipFrames:completion:")]
	void LogException (string name, string reason, [NullAllowed] string domain, nint skipFrames, [NullAllowed] BGSNetCompletionHandler completion);

	[Static]
	[Export ("logUnhandledException:reason:completion:")]
	void LogUnhandledException (string name, string reason, [NullAllowed] BGSNetCompletionHandler completion);

	// ---- blackout (P3: K1). Lock-only setters, ordered with later calls (workbook 5.6.2).
	[Static]
	[Export ("startBlackout")]
	void StartBlackout ();

	[Static]
	[Export ("endBlackout")]
	void EndBlackout ();

	[Static]
	[Export ("isBlackout")]
	bool IsBlackout ();

	// ---- launch options in effect (P2: A8). Never nil per the header; the facade strips $$ keys.
	[Static]
	[Export ("getLaunchOptions")]
	NSDictionary<NSString, NSObject> GetLaunchOptions ();

	[Static]
	[Export ("getHostLaunchOptions")]
	NSDictionary<NSString, NSObject> GetHostLaunchOptions ();

	// ============ facade additions, commit group 2 ============
	// ---- spans (P3: J1). The SDK returns a shared no-op span when APM is off or there is no active span: every call is safe.
	// The native "active span" is per thread; the facade keeps its own async-aware active span and passes parents explicitly.
	[Static]
	[Export ("startTransactionWithName:operation:")]
	IBGSTransaction StartTransaction (string name, string operation);

	[Static]
	[Export ("startTransactionWithName:operation:attributes:")]
	IBGSTransaction StartTransaction (string name, string operation, [NullAllowed] NSDictionary<NSString, NSObject> attributes);

	[Static]
	[Export ("startSpanWithOperation:description:")]
	IBGSSpan StartSpan (string operation, [NullAllowed] string description);

	[Static]
	[return: NullAllowed]
	[Export ("getActiveSpan")]
	IBGSSpan GetActiveSpan ();
}
