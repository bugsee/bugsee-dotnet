# Android feedback binding surface

Project: `src/Bugsee.Feedback.Android.Bindings` (net8.0-android). Pin: `com.bugsee:bugsee-android-feedback` **7.7.0**, read from
`${BugseeAndroidFeedbackSdkVersion}` in `build/Versions.props` (mirror of `versions.json` `android.feedbackSdk`); it ships together with
the core of the same version, and a test holds the two equal. The AAR is downloaded from Maven Central only, to a `.partial` name,
verified against the SHA-256 in `maven-pins.json` (and Central's `.sha1`, which only detects corruption), then moved into place; a cached
file is verified again on every build and a bad one is deleted.

Facade rows served: I1 (feedback UI: `showFeedbackActivity`, `setDefaultFeedbackGreeting`, `setOnNewFeedbackListener`) and H2 (feedback
appearance names). Group 2 of module P1.

## How the facade reaches the add-on

The SDK hands the extension out through the generic `Bugsee.ext(Class<T extends Extension>)`. That stays out of C#. One hand-written Java
helper, `FeedbackAccess`, makes the call and forwards the three public feedback calls; every method returns a `bool` and never throws
(no extension, or a throwing one, is `false`). The only log line names the operation and the exception class (workbook 1.6). It runs on a
host JVM in `tests/Bugsee.Android.Bindings.Tests/FeedbackHarness` against the pinned core and feedback classes.

## Bound types

| Type | Why it is bound |
|---|---|
| `com.bugsee.dotnet.feedback.FeedbackAccess` | The hand-written helper: `isAvailable`, `show`, `setGreeting`, `setListener`. The only way managed code reaches the add-on. |
| `com.bugsee.library.contracts.appearance.FeedbackAppearance` | The SDK's own feedback appearance names (`Feedback::BackgroundColor`, ...), constants only, so the facade's table is extracted from the SDK (design rule 7). The Kotlin `Companion` field is removed. |
| `com.bugsee.library.contracts.feedback.FeedbackListener` | The two-method interface the managed side implements (`onNewMessagesReceived(List<String>)`, `onNewMessageSent(String)`). Messages arrive as plain strings. |
| `com.bugsee.library.contracts.lifecycle.FeedbackLifecycleEvents` | The two lifecycle names the add-on raises (`BeforeFeedbackShown`, `AfterFeedbackShown`), as constants, for the facade's lifecycle mapping. |

## Deliberately NOT bound

- `com.bugsee.library.BugseeFeedback` (the implementation), `BugseeFeedbackInitProvider` and everything under `com.bugsee.library.feedback`
  (the obfuscated internals and `FeedbackActivity`): reached only through the SDK.
- `com.bugsee.library.contracts.extensions.Feedback` and `Extension`: the interface the helper calls; it extends an unbound core type.
- `FeedbackMessage` and `FeedbackMessageType`: the listener delivers plain strings, nothing hands out a message object.

## Runtime dependencies (NOT verified in a .NET app)

The feedback AAR's Gradle runtime dependencies (read from its published `.module` file; a .NET app has to supply them):

| Dependency | Required version |
|---|---|
| `androidx.core:core-ktx` | 1.10.1 |
| `androidx.appcompat:appcompat` | 1.6.1 |
| `androidx.lifecycle:lifecycle-runtime-ktx` | 2.6.2 |
| `com.google.android.material:material` | 1.13.0 |
| `com.mohamedrejeb.richeditor:richeditor-compose` | 1.0.0-rc13 |
| `androidx.compose:compose-bom` (import) | 2024.02.00 |

This binding does **not** declare them: the Xamarin.AndroidX NuGet packages current on nuget.org are built for newer Android APIs than the
net8.0-android 34 workload, and `richeditor-compose` (Kotlin Multiplatform) has no NuGet package. How a customer app obtains them
(`AndroidMavenLibrary` with `Bind="false"`, or matching NuGet versions) is open and belongs to the packaging phase and device verification
(V). Until that is decided the feedback UI will fail to inflate in an app that lacks them; `FeedbackAccess.show()` then returns `false`
or the activity fails to start (not observed here, no device run).

Both namespaces `Com.Bugsee.Library.Contracts.Appearance` and `...Lifecycle` also exist in the core binding with different types; the
types in each assembly are distinct, so there is no clash unless a consumer imports both and names a type that exists in both (none does).

## Manifest

The feedback AAR carries its own manifest: `FeedbackActivity`, the `INTERNET` permission and `BugseeFeedbackInitProvider` (initOrder 200,
which registers the extension). Our helper AAR carries an empty manifest. The Gradle plugin's strip list (which names
`BugseeFeedbackInitProvider`) is not part of a .NET build, so nothing removes the provider.

## Verification, and what was not verified

Done here: build of the binding; the trimmed `api.xml.fixed` compared with this document; the SHA-256 pin; the helper on a host JVM.
Not verified: that the feedback UI runs on a device or emulator, that the runtime dependencies resolve in a .NET app, R8 behaviour, the
`FeedbackLifecycleEvents` names being delivered through the wrapper's lifecycle channel.
