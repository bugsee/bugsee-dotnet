// Hand-written enum shells. Every VALUE here must equal the pinned SDK header's (workbook 8.5.2);
// the binding tests compare each one with native-surface.json, which scripts/extract-surface.py
// writes from the headers. Do not renumber from memory: run the script and the tests.
using System;
using ObjCRuntime;

namespace BugseePlugin.Bindings.iOS;

/// <summary>BugseeSeverityLevel (BugseeConstants.h). Note iOS names value 1 "Low"; Android names it VeryLow.</summary>
[Native]
internal enum BugseeSeverityLevel : ulong
{
	Low = 1,
	Medium = 2,
	High = 3,
	Critical = 4,
	Blocker = 5,
}

/// <summary>BugseeCrashSignals (BugseeConstants.h, NS_OPTIONS). The facade passes the chosen mask to
/// <c>BGSNetBridge.LaunchWithToken</c>; there is deliberately no mask chosen in this assembly.</summary>
[Native]
[Flags]
internal enum BugseeCrashSignals : ulong
{
	None = 0,
	Abrt = 1,
	Segv = 2,
	Bus = 4,
	Ill = 8,
	Fpe = 16,
	Trap = 32,
	All = 63,
	Default = 128,
}

/// <summary>BugseeLogLevel (BugseeLogger.h). Error=1 .. Verbose=5.</summary>
[Native]
internal enum BugseeLogLevel : ulong
{
	Invalid = 0,
	Error = 1,
	Warning = 2,
	Info = 3,
	Debug = 4,
	Verbose = 5,
}

/// <summary>BGSLogEventSource (BugseeSPI.h, NSInteger). Not every value is accepted on the wrapper
/// channel: the SDK coerces anything but Custom/WebView/StdOut/StdErr/Unknown to Custom.</summary>
[Native]
internal enum BGSLogEventSource : long
{
	Unknown = 0,
	StdOut = 1,
	StdErr = 2,
	OSLog = 3,
	Bugsee = 4,
	WebView = 5,
	Custom = 98,
	Internal = 99,
}

/// <summary>BugseeNetworkType (BugseeNetworkEvent.h). Anonymous enum with implicit values.</summary>
[Native]
internal enum BugseeNetworkType : ulong
{
	Network = 0,
	WebSocket = 1,
	UDPSocket = 2,
}

/// <summary>BGSSpanStatus (BGSSpan.h). The facade maps its own status by name; the values are the SDK's.</summary>
[Native]
internal enum BGSSpanStatus : long
{
	Ok = 0,
	Error = 1,
	Timeout = 2,
	Cancelled = 3,
	DeadlineExceeded = 4,
	Unknown = 5,
}
