# iOS feedback binding surface

Project: `src/Bugsee.Feedback.iOS.Bindings` (net8.0-ios). Pin: Bugsee Feedback add-on **7.2.0**
(`native.json`, mirror of `versions.json` `ios.feedbackSdk` / `ios.feedbackSource` and of `BugseeIosFeedbackSdkVersion` in
`build/Versions.props`), built against exactly the core pinned in `BugseeIosSdkVersion`. Facade rows served: I1 (feedback UI) and H2 (feedback
appearance names, which live on the core `BugseeTheme`, see `../../Bugsee.iOS.Bindings/native-surface.json` "theme"). Group 2 of module P1.

## Why a glue, and why the add-on is built here

- The add-on is a **Swift source package** (`github.com/bugsee/feedback-spm`, products `BugseeFeedback` plus the Objective-C
  auto-register shim `BugseeFeedbackAutoRegister`). Its Package.swift pins the core with `exact:` because the SPI it uses (`Bugsee.SPI`) "may
  change in any core release". There is no prebuilt binary.
- `scripts/fetch-feedback.sh` downloads the archive of the pinned **commit** and verifies its SHA-256 (pinned in `native.json` and
  `versions.json`) before it unpacks anything. `scripts/build-feedback.sh` refuses to build unless the add-on's `exact:` core pin equals
  `BugseeIosSdkVersion`, copies the add-on's two targets **unmodified** into a generated package next to `glue/`, and builds a dynamic
  `BugseeFeedbackNet.framework` per slice (iOS device, iOS simulator arm64 + x86_64) with `BUILD_LIBRARY_FOR_DISTRIBUTION=YES`, then
  `-create-xcframework`. The core is not embedded: the framework links `@rpath/Bugsee.framework/Bugsee`, which the core binding already
  ships. The add-on's `PrivacyInfo.xcprivacy` is copied into the framework (SPM leaves it in a resource bundle).
- The Swift class `BugseeFeedback` has the Objective-C **runtime** name `_TtC14BugseeFeedback14BugseeFeedback`; a binding with
  `Name = "BugseeFeedback"` would not resolve. The glue imports the Swift module (`@import BugseeFeedback;`), where the right name is used.
- The add-on keeps its listener **weak**: the glue owns the listener object (and so the managed callbacks) until it is replaced or removed.
- Presenting the UI touches UIKit: the glue hops to the main thread (inline on main, `dispatch_async` otherwise, never a wait).
- The add-on registers itself with the core SDK from the shim's `+load`; registration must happen **before** launch (iOS sync report 5.6
  item 6). `+ensureRegistered` is the explicit, idempotent fallback (a static link without `-ObjC` can dead-strip the shim).

## Bound members of `BGSNetFeedback`

| Selector | Hop | Plan row | Why |
|---|---|---|---|
| `ensureRegistered` | none | I1 feedback | The add-on's own `+register`; idempotent; call before launch |
| `isAvailable` | none | I1 feedback | True when the core SDK holds the extension right now (`+[Bugsee ext:]`) |
| `show` | main (async off main) | I1 feedback | Presents the feedback UI |
| `setGreeting:` | none | I1 feedback | Default greeting for an empty conversation; nil clears |
| `setHandlersReceived:sent:` | none | I1 feedback | Installs the inbound and the sent callbacks; both nil removes the listener; the glue retains it |

Block types: `BGSNetFeedbackReceivedHandler` (inbound texts) and `BGSNetFeedbackSentHandler` (the text the user sent). Everything is `[Internal]`;
the customer API is `Bugsee.Feedback` (`InternalsVisibleTo`).

## Deliberately NOT bound

- `BugseeFeedback`, `BugseeFeedbackExtension`, `BugseeFeedbackListener`, `BugseeFeedbackMessageType` and the Swift value protocol
  `BugseeFeedbackMessage`: Swift types with mangled runtime names; the glue talks to them from Objective-C.
- `BugseeFeedbackAutoRegister`: an empty marker class that only hosts the `+load`.
- Appearance: `feedback*` properties are on the core `BugseeTheme` and are reached by name through the core glue's `setAppearanceValue:forName:`.

## Tests

`tests/Bugsee.iOS.Bindings.Tests/FeedbackBindingTests.cs`: pins tied to `versions.json`, `Versions.props` and the verbatim `Package.swift` of the tag (git
blob id recorded); the fetch script hashes before it unpacks and really rejects a wrong archive; the build script refuses a core mismatch and
uses no network; the glue source (no log, no wait, one `register`, hop shape, strong listener); the binding equals the glue header; and the
glue **on the host** against a stub add-on (`glue-host-tests/`): the hop is inline on main and asynchronous otherwise, the listener survives
because the glue retains it, a throwing handler never reaches the add-on, nil/nil clears. When `native/BugseeFeedbackNet.xcframework` exists, a
further test checks that it exports the glue and links the core.

## Not verified

- The add-on on a device or simulator: nothing here ran the feedback UI, the chat, the server calls, or the callbacks from the real add-on.
  The host harness proves the glue's own logic only.
- That registering through the shim at image load works for a net-ios app (static dead-stripping, `-ObjC`, load order against the core glue's
  `+load`): not run in an app.
- `dotnet build` of this binding links `BugseeFeedbackNet.xcframework` as a framework reference; an app that uses it was not linked or run.
- The privacy manifest placement inside the framework for App Store review: copied, not submitted.
- Xcode 27.1 built the framework with the net8 iOS workload's older expectations: the framework builds; an app linking it was not built.
