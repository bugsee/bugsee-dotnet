// Binding contract for the Bugsee Feedback add-on glue (glue/include/BGSNetFeedback.h). Everything is [Internal]: the customer API is
// the Bugsee.Feedback assembly (InternalsVisibleTo), never these types. The add-on itself is not bound: its classes are Swift
// with mangled runtime names, and the glue owns the listener the add-on holds weakly (docs/binding-surface.md).
using Foundation;
using ObjCRuntime;

namespace BugseePlugin.Bindings.iOS.Feedback;

[Internal] delegate void BGSNetFeedbackReceivedHandler (string[] texts);
[Internal] delegate void BGSNetFeedbackSentHandler (string text);

/// <summary>The glue: registration, availability, the feedback UI, the greeting and the listener. Static members only.</summary>
[Internal]
[BaseType (typeof (NSObject), Name = "BGSNetFeedback")]
interface BGSNetFeedbackBridge
{
	// The add-on's own +register (idempotent on the core side); must run BEFORE the SDK launches.
	[Static]
	[Export ("ensureRegistered")]
	void EnsureRegistered ();

	[Static]
	[Export ("isAvailable")]
	bool IsAvailable ();

	// Inline on the main thread, asynchronous hop otherwise; never blocks the caller.
	[Static]
	[Export ("show")]
	void Show ();

	[Static]
	[Export ("setGreeting:")]
	void SetGreeting ([NullAllowed] string greeting);

	// Both null removes the listener. The glue keeps it alive (the add-on holds it weakly). Callbacks arrive on the main queue.
	[Static]
	[Export ("setHandlersReceived:sent:")]
	void SetHandlers ([NullAllowed] BGSNetFeedbackReceivedHandler received, [NullAllowed] BGSNetFeedbackSentHandler sent);
}
