# Cross-platform wrapper implementation workbook

**Status:** Living (2026-10-06). Tracks the SDKs; sections depending on
in-flight work name the issue.
**Scope:** How to implement a Bugsee wrapper against the 7.x native SDKs, in the
order the work has to happen. Step-by-step guidance, not a wire format.
**This document is NOT the authority for any contract it describes.** The specs
it links to are. Where this workbook and a spec disagree, the spec wins and this
page is wrong. It exists because knowing the contracts is not sufficient to
implement against them in the right order, and because several of the costly
mistakes are invisible to every test a wrapper author would naturally write.
**Provenance:** Written from the React Native wrapper's implementation against
Android 7.3.0 (now released) and iOS 7.0.0-beta3, continued through capture,
exceptions, reporting, notifications, spans, appearance, feedback and
build-time symbol upload. Most traps recorded here were hit there, the rest
come from source audits of both SDKs, and the device procedures in Part 10
were executed on hardware, including a physical-iPhone pass (Task 3.H).
**Changes (2026-09-29):** landed the wrapper's Phase 5 (attributes and user
identity) and Phase 6 (secure rectangles and the managed view hierarchy), plus
the physical-device hardware pass. New 3.5–3.7, attribute read-back
verification, the shared 2^63 numeric bound, the iOS archived-size limit, and
Android's persisted-copy float widening. New 6.5–6.7, the per-owner secure
rectangle registry, continuous re-measurement, and Android's display-origin
refresh. New 7.8, answering `vh` from the framework's own tree — privacy,
robustness and bounds units, with the React fiber walk as the worked example.
New trap in the report-handler per-path table: iOS recovered-report edits are
best-effort until a pending SDK fix. New 10.5–10.7, the physical-device
harness, never contacting a real endpoint with a placeholder token, and pixel
assertions from decoded bundle media. New 9.6 and 1.1.4, Android 7.3.0's
option-surface changes and the mavenLocal pinning trap.
**Changes (2026-10-03):** the reference wrapper's later surface. New 2.5:
`launch` off the main thread does not start the SDK. Hop the calls that start
the SDK or touch UIKit. Do not hop channel submit, filter install, report
completion, or the `vh` reply. New 5.3.4–5.3.5: the framework HTTP stack the
SDK does not instrument, the iOS 7.0.0-beta3 network-event factory that
returns nil, and the two breadcrumb level enums (they are inverted). New 5.5,
the console echo and the filter you install — a different timer from 5.4, and
a different timer per provider. New Parts 11–16: managed exceptions (the
simulator compiles them out; beta3 does not recover an unhandled exception
from `override_report.plcrash`; Android 7.3.0 files two reports for one
unhandled exception), the three reporting operations, notifications and spans,
appearance, feedback as its own artefact, and symbol upload. The debug id in
the report has to be the id on the file you upload, injected into the artifact
the program loads.
**Changes (2026-10-06):** traps from the reference wrapper's Phase 13
review gate and its device runs. New 1.6, nothing from a native error or a
user value in a reject or a log. New 5.6, a fire-and-forget bridge call is
queued and a synchronous one is not, so a later call overtakes it. New 6.8,
secure rectangles from a second native surface (a modal). 10.6 extended with
the CI form of the placeholder-token rule and the iOS Metal cold start. New
10.8, a scenario must produce the event it filters. New 16.18, the source-map
chain, which supersedes 16.9, 16.12 and 16.15 for that upload, and 16.19, the
frame with no position. New Part 17, build-tool integrations that edit the
customer's files, and 10.9, mutation gates (all landed: #46, #49, #54). New
10.8.3, iOS drops a customer URL containing `bugsee` before beta5. Part 11 and
the iOS notes follow beta4 and beta5: #177 landed in beta4, and beta5 fixes the
intermittent crash recovery (`bugsee-cocoa#191`, via #194) and the URL filter
(`#192`, via #193).
**Changes (2026-11-09):** the breadcrumb filter flag and the iOS timestamp API. New
5.3.6, `addBreadcrumb(.., requiresFiltering)` (Android `v7.5.0`, iOS 7.0.0): the
fallback, the iOS no-clamp trap and the per-platform timestamp rule. 5.2.5 and 5.2.8
now say the timestamped `log` and `currentTimeMillis()` exist on iOS from 7.0.0, and
5.2.5–5.2.7 scope the monotonic-clock wording to Android and note that the iOS SDK clock
is the wall clock.
**Area:** `sdk/`. See the [repository index](../../README.md).

---

**Who this is for.** Anyone implementing or rewriting a Bugsee wrapper — Flutter,
Unity, .NET, Capacitor, Cordova, KMP — against the 7.x native SDKs. React Native
is the reference implementation; every step below was executed there, and most
traps were hit there first.

**How to use it.** Work top to bottom. Each step says what to do, why, and what
goes wrong. Do not skip Part 0: two of the longest detours in the reference
implementation were caused by starting at Part 2.

**Status.** Living document. Where a step depends on SDK work still in flight it
says so and names the issue.

---

## Part 0 — Orientation

### 0.1 Where the contracts live

| What | Where | Read it for |
|---|---|---|
| Cross-SDK specs | **this repository** | The normative contracts |
| Options registry | [`sdk/options/`](../options/) | Every `com.bugsee.option.*` key, types, defaults |
| Wrapper channel | [`sdk/wrapper-channel/`](../wrapper-channel/) | Submitting host logs, network events, breadcrumbs |
| Wrapper data requests | [`sdk/wrapper-data-requests/`](../wrapper-data-requests/) | `requestData` flows: type strings, budgets, payloads |
| Embedder `Report` contract | [`sdk/report-contract/`](../report-contract/) | What an embedder may do to a report |
| Recovered-report identity | [`sdk/report-identity/`](../report-identity/) | `identity_source`, crash-across-update |
| Bundle format | [`sdk/reporting/bundle/`](../reporting/bundle/) | What actually reaches the server |
| Android SDK | `github.com/bugsee/bugsee-android` | `library/src/main/java/com/bugsee/library/contracts/**` |
| iOS SDK | `github.com/bugsee/bugsee-cocoa` | `BugseeDev/BugseeLib/BugseeLib/BGSContracts.h` |

**The files you will read most:** Android's
`contracts/internal/BugseeWrapper.java` and `BugseeWrapperChannel.java`, and iOS's
`BGSContracts.h`. Between them they define the whole wrapper surface.

- [ ] **0.1.1** Read `sdk/wrapper-channel/`, `sdk/wrapper-data-requests/` and
      `sdk/report-contract/` end to end before writing code.
- [ ] **0.1.2** Clone both SDKs. You will need them: the specs are good but not
      complete, and several answers exist only in source.

### 0.2 Treat the SDK source as the reference, and the doc comment as a hint

The wrapper surface is an **internal** contract between the SDKs and the
wrappers. It is deliberately not public API, and several of its doc comments are
written generically on purpose.

**Trap.** Android's `DataRequestProvider` Javadoc describes "configuration
information, user data, or system information". Its single real caller asks for
one type, `"vh"`, expects a `String`, and discards the answer after 500 ms. None
of that is in the Javadoc.

- [ ] **0.2.1** When a contract is vague, find the caller. `grep` for the method
      in the SDK's own source before deciding what it means.
- [ ] **0.2.2** If you had to read source to implement a flow correctly, that is
      a spec gap — file it here. The next wrapper pays the same
      cost otherwise.

### 0.3 Versions and floors

| Thing | Minimum | Why |
|---|---|---|
| Android SDK | **7.3.0** (released, on Maven Central) | Wrapper channel, async `vh` reply, `$$WRAPPER`, report-contract methods, report-handler thread and delivery rules, the option-surface changes in 9.6. None of it is in 7.2.0 |
| iOS SDK | **7.0.0-beta3** | Wrapper channel, recovery `isTerminating = NO`, report `type`, path/bytes attachments, typed severity, screenshot display ids. None of it is in beta2 |
| Android Gradle plugin | **4.0.7** | 4.0.6 silently breaks every extension — see 1.4 |
| Android `minSdk` | **21** | The SDK's own floor; do not raise it |
| iOS deployment target | **15.0** | Forced by the toolchain, not by Bugsee |
| iOS distribution | **SPM** | CocoaPods is retired upstream. A host that needs a podspec vendors the published zip |

The reference wrapper has since moved its pin to **7.0.0-beta5**. Beta4 ships
the unhandled-exception recovery (`bugsee-cocoa` #177) and the global-attribute
fix (#164); beta5 fixes intermittent crash recovery (#191) and the iOS
own-traffic URL filter (#192). Take the highest beta your matrix allows, and
read the Part 10 and 11 traps against the version you pin.

Code written against iOS beta2 does not compile on beta3: the public
`+log:level:enforceFiltering:` is now `+log:level:requiresFiltering:`, with no shim.

- [ ] **0.3.1** Pick your host-framework floor from **download data**, not from
      the newest release. The reference implementation chose React Native 0.81
      because it covered ~83% of installs where the next version covered ~60%.
- [ ] **0.3.2** Record every pinned version in **one file** with provenance, and
      write a test that fails when a copy drifts. You will have at least four
      copies (dependency manifest, lockfile, podspec/equivalent, CI matrix).

---

## Part 1 — Before you write any wrapper code

### 1.1 Pin versions in one place

- [ ] **1.1.1** One machine-readable file holds every native version.
- [ ] **1.1.2** A test asserts every other copy matches it.
- [ ] **1.1.3** Verify the guard by changing one copy and watching the suite fail.
      A drift guard you have not seen fail is a guard you are trusting on faith.
- [ ] **1.1.4** **Never leave a local-package-repository resolution enabled
      once you're pinned to a released version.** If you pinned a
      not-yet-released build from your own machine's local package cache
      during development (Android: a `mavenLocal()` block resolving a
      `SNAPSHOT`), remove that resolution path entirely on release, not just
      reorder it after the real repository. A locally cached artefact with
      the same version string as the one you intend to ship can still be
      picked up by a release build on any machine that happens to have it
      cached — silently shipping a build nobody else can reproduce, and one
      that a clean CI machine would never catch, because it has no local
      cache to be poisoned by. Assert it directly: a test that fails when any
      tracked build file enables a local-repository resolution at all, once
      the pin is a released version.

### 1.2 Declare *all* the artefacts you need

**Trap, cost: half a day.** Native crash detection on Android is a **separate
artefact**. Declaring only `com.bugsee:bugsee-android` produces an SDK that looks
correctly integrated, builds green, and reports **no native crash at all**.

- [ ] **1.2.1** Android: declare `com.bugsee:bugsee-android-ndk` alongside the core.
- [ ] **1.2.2** Assert it at build level, not by inspection — a test that reads
      the dependency declaration and fails when the NDK artefact is missing.
- [ ] **1.2.3** Verify on a device by **crashing**, not by a cold-start count: a
      real `SIGSEGV` (10.3.1) must produce a report. A cold start loads **three**
      distinct `libbugsee*.so`. Across a signal crash and the relaunch there are
      four: `libbugsee-crashcp.so`, `libbugsee-crashpad-handler.so`,
      `libbugsee-crashpad-trampoline.so`, `libbugsee-native.so`. The crashpad
      handler is started lazily, only at a crash.

**Trap: a Java crash proves nothing about the NDK.** A "native crash" test that
throws on the JVM (a host `testNativeCrash` that raises a Java exception, say)
never starts the crashpad handler, so the fourth name never appears and the NDK
path is never exercised. Crash with a real signal:
`run-as <pkg> kill -11 <pid>` or a native `SIGSEGV`.

### 1.3 Know which optional modules exist

`bugsee-android-{ndk,feedback,okhttp,ktor-2,ktor-3,cronet,compose,leak}`. Each is
opt-in and each is invisible when absent.

### 1.4 Android Gradle plugin: use 4.0.7 or later

**Trap, cost: a day, and it is not yours.** The plugin strips Bugsee extension
`<provider>` entries from the merged manifest and compensates by injecting each
extension's registration into `BugseeInitProvider.initializeExtensions()`. In
**4.0.6** the injection is skipped for R8-minified classes — and the published SDK
self-minifies — so the strip happens and the injection does not. Every extension
silently never registers.

- [ ] **1.4.1** Pin the plugin to **4.0.7+**.
- [ ] **1.4.2** Verify once on a device: `adb logcat | grep -oE "libbugsee[a-z-]*\.so" | sort -u | wc -l`
      → on a cold start **1 is broken, 3 is fixed**. Use *distinct* library
      names, not occurrences, and capture for ≥30 s. The crashpad handler is a
      separate process exec'd only at a signal crash, so it adds the fourth name
      only after one (1.2.3); `ps -A` shows no handler before that.

### 1.5 Know what your host bridge does to nulls and strings

Every payload you send native crosses your framework's bridge first, and bridges
differ per platform in ways no unit test on either side can see.

**Trap: nested nulls vanish on one platform.** React Native's TurboModule bridge
on iOS drops every `null` nested in an object argument: `RCTTurboModule.mm`
`convertJSIObjectToNSDictionary` skips members that convert to `nil` unless
`enableModuleArgumentNSNullConversionIOS()` is set, and it defaults to off (RN
0.87.1). Android's `ReadableMap` keeps them. Event params lose their `null`
values, and any patch where `null` means "clear" or "remove" (a summary cleared,
an attribute removed) silently does nothing, on iOS only. A native unit test that
hands in `NSNull` directly passes anyway.

- [ ] **1.5.1** Check your bridge's null semantics for nested object arguments on
      **both** platforms, with a device test. Flutter's standard codec and others
      behave differently, which is why this is a check, not a rule.
- [ ] **1.5.2** If either platform drops nulls, send object payloads as **JSON
      text** and parse it natively (`NSJSONSerialization` keeps `NSNull`;
      `org.json` gives `JSONObject.NULL`, which you map to `null`).

**Trap: a lone surrogate rejects the whole payload on iOS.** `JSON.stringify`
escapes a lone UTF-16 surrogate as `\ud800`. iOS `NSJSONSerialization` rejects
that input outright and Android accepts it. So a host string cut mid-emoji
(`text.slice(0, 100)`) drops a whole event or rejects a whole report patch, on
iOS only.

- [ ] **1.5.3** Before encoding JSON text, replace lone surrogates with U+FFFD in
      the managed runtime, in keys and values. That is what direct string
      bridging did anyway.

### 1.6 Nothing from a native error or a user value crosses into a reject or a log

**Trap, cost: a privacy defect in every bridge method.** A native exception's
message routinely carries the value that failed: an attribute value, a file
path, a URL, a token fragment. A bridge that rejects with `e.getMessage()`
(or `error.localizedDescription`) hands that to the managed runtime, and a
bridge that logs it hands it to the SDK, which **captures the app's own log
output into the report**. The value the customer's filter was installed to
remove arrives in the report through the wrapper's own error path. Logging an
`NSError` whole with `%@` is the same leak, because it prints `userInfo`.

- [ ] **1.6.1** Every reject and every native log line names the **operation**
      or the **exception class**, never the message and never a value.
      Developer-chosen identifiers (an attribute name, a patch key, an event
      name, an option key) may be named. Values may not.
- [ ] **1.6.2** Route the one unavoidable read of a native error text through a
      single audited reader, and let it follow only your own error domains. Build
      every bridge-made error with a literal description.
- [ ] **1.6.3** Validation errors in the managed layer follow the same rule:
      they name the identifier, not the value (3.5 has the numeric case). A
      `console` line the package itself writes carries the error's class name.
- [ ] **1.6.4** Enforce it with a scanner, not review. Scan each package **as it
      ships** (the published file list, native and managed source), fail on a
      language the scanner cannot read, and list the known gaps in the scanner's
      header. A test that feeds the helper a hostile message proves only that the
      helper is safe, not that any call site uses it; the reference
      implementation dropped those tests for that reason.

*Reference implementation:* [`bugsee-react-native#45`](https://github.com/bugsee/bugsee-react-native/pull/45) —
`BGSRNErrorMessage` on iOS, operation-only rejects on Android, and the scanner
`scripts/raw-messages.ts`. `scripts/__tests__/raw-messages-tree.test.ts` runs it
over each package as published (`android/`, `ios/`, `src/`), and
`scripts/__tests__/raw-messages.test.ts` holds the fixture rules.

---

## Part 2 — Register the wrapper before the SDK launches

**This is the most important step in the workbook, and the easiest to get wrong,
because the wrong version passes every test you would naturally write.**

### 2.1 Why

The SDK reads the wrapper while building a report's environment and while
dispatching report handlers. Both happen during `launch()`, including recovery of
a crash from the previous run. A wrapper registered from your managed runtime
(Dart, JS, C#, Kotlin/Native) is registered **too late** for all of it.

It fails **only on a relaunch after a crash** — the one run nobody exercises by
hand.

### 2.2 Android — a `ContentProvider` at `initOrder="200"`

Under auto-init the SDK launches from `BugseeInitProvider`, a `ContentProvider`,
which runs **before** `Application.onCreate` — before any app code at all. The
only thing that can run earlier is another provider with a higher `initOrder`.

- [ ] **2.2.1** Ship a `ContentProvider` in your AAR at `android:initOrder="200"`.
- [ ] **2.2.2** Extend `BugseeExtensionInitProviderBase`. It wires
      `BugseeContextProvider` before your body runs; without it, anything reading
      the global context sees `null` and degrades silently.
- [ ] **2.2.3** Call `Bugsee.setWrapper(...)` from `onExtensionCreate()`.

**Naming trap, and it is a landmine.** The Gradle plugin strips every provider
matching:

```
^.*\.Bugsee[A-Za-z0-9_]+InitProvider$
```

It checks **neither the package nor whether the injection target exists**, and the
injected call is swallowed by a catch-all. So a provider named
`BugseeWrapperInitProvider` is deleted from every customer's APK, on **every**
plugin version, with a green build and no warning.

- [ ] **2.2.4** Do **not** name your provider `Bugsee<Anything>InitProvider`.
- [ ] **2.2.5** Put the regex in a test so a change on the plugin side surfaces as
      a disagreement rather than a silent strip.

### 2.3 iOS — just register before `launch`

`+setWrapper:` is a plain singleton write with no launch dependency, and nothing
in the SDK clears it. There is no auto-init ordering problem.

- [ ] **2.3.1** Register from your native module's own construction, before
      `+launchWithToken:`.

### 2.4 Register identity natively, refine from the runtime later

What you can know without a runtime: wrapper **type** and **version** (compile-time
constants). What you cannot: host-framework version, engine, build configuration.

- [ ] **2.4.1** Register type + version natively at provider/module construction.
- [ ] **2.4.2** Replace with the full identity once the runtime is up.
- [ ] **2.4.3** Keep the type string in **one** place per platform and test that
      the native and managed copies agree. Two spellings register two different
      wrappers depending on how far start-up got.

### 2.5 On iOS, call the SDK on the main thread

**Trap, cost: a launch that logs and does not start.** iOS rejects `launch`
from any thread but main and does not start the SDK. A managed runtime's
native bridge delivers calls on a background queue. Android's methods are
thread-safe and are called on the bridge's own thread.

The hop runs inline when you are already on main. A synchronous dispatch onto
the main queue from the main thread deadlocks, and the host does sometimes
invoke you there.

**A green device launch does not prove the hop.** Some entry points arrive on
main by accident, the test passes, and the next entry point — reached from the
bridge queue — never starts the SDK.

- [ ] **2.5.1** Hop the calls that start the SDK or touch UIKit — `launch`,
      `stop`, `showReportDialog`, `deleteCollectedDataOnDevice`. Off the main
      thread the hop is asynchronous. Inline if you are already there. A
      synchronous hop from the bridge queue deadlocks when the SDK then needs
      that queue. Use a synchronous hop only for registration that must finish
      before the caller continues. A promise resolves from inside the hop for
      those four calls, and only those. **A setter that must stay ordered with a
      later returning call** (appearance, span and transaction setters, 5.6.2a,
      13.6) is a different case: it **returns a value, never a promise**, and
      hops with `BGSRNRunOnMainSync` or your host's equivalent, on the runtime
      thread, where nothing on main waits for the runtime. A promise is queued
      like a `void` call (5.6), so a promise-returning setter loses its order
      against the returning call that follows it.
- [ ] **2.5.2** Do not hop channel `log`, `addNetworkEvent`, or
      `addBreadcrumb`. Their filter runs on the caller thread (5.4). Do not
      hop filter install: an asynchronous hop lets the next line through
      before the filter exists (5.5.4). Do not hop report-handler completion,
      report-proxy reads and writes, or the `vh` reply. The SDK is not waiting
      on the main thread for those, and queuing them behind UI work eats the
      deadline (8.1).
- [ ] **2.5.3** Assert the thread in a test that does not depend on a device.

---

## Part 3 — Identity

- [ ] **3.1** Implement `getWrapperType` / `getWrapperVersion` / `getWrapperBuild`
      / `getContext` (iOS: `wrapperType`, `wrapperVersion`, `wrapperBuild`,
      `context`).
- [ ] **3.2** `context` is `String → String` on both platforms. Drop non-string
      values rather than stringifying them.
- [ ] **3.3** Report `"unknown"` rather than an empty string for a missing fact.
      An empty version reads as "this wrapper has no version".
- [ ] **3.4** Pass identity in launch options too: iOS `wrapper_info`, Android
      `com.bugsee.option.$$WRAPPER`. Both are read **only when no wrapper object
      is registered**, so they are a fallback, not a second source. Android
      stringifies non-string `context` values there rather than dropping them;
      drop them yourself (3.2) so both routes agree.

### 3.5 Custom attributes: verify by reading back, never trust the return value

Neither SDK reports a dropped value truthfully. Android's public setter is
`void`; iOS returns success even when it silently drops a value for size.

- [ ] **3.5.1** Domain: accept only what both platforms take —
      `string | number | boolean`. Android also takes `Set<String>`, and iOS
      takes any property-list object; neither is common to both, so accept
      neither.
- [ ] **3.5.2** Numbers: reject non-finite values and anything with
      `|v| ≥ 2^63` (`9223372036854775808`) **before** crossing. Android's JSON
      writer sends any integral value through `longValue()`, so an accepted
      value at or above `2^63` silently becomes `Long.MAX_VALUE` in the
      bundle — reject it in the wrapper instead of letting it clamp. If your
      wrapper also crosses event parameters or trace values through the same
      bundle, share one bound across all three: they hit the same writer.
- [ ] **3.5.3** Strings: Android's own per-value cap is 1024 UTF-16 units;
      enforce it in the wrapper so both platforms reject the same oversized
      input instead of one silently truncating or dropping it later.
- [ ] **3.5.4** After every `set`, read the value back from the SDK and
      reject visibly if it doesn't match what you sent. This is the only way
      to observe iOS's byte-based archive-size limit, which nothing in the
      SDK's return value, and no length check you can run in the wrapper,
      predicts exactly (next trap).

**Trap: never echo the rejected value in an error message.** A number near
the `2^63` boundary rounds under ordinary string/template-literal conversion
(`1e19` prints as `10000000000000000000`; `2^63` itself as
`9223372036854776000`), so a message built by interpolating the value lies
about what was actually sent or rejected. Name the path and print the bound
as an exact decimal derived from a big-integer type, never the value itself.

**Trap: the iOS archived-size limit has no clean character cutoff.** iOS
archives the value (`NSKeyedArchiver`) and drops it, while still reporting
success, once the archive exceeds a fixed byte limit — observed as 1124 bytes
on a 7.0.0-beta3 binary. Archive overhead means the *safe* length of a plain
ASCII string is well under its raw character count. In practice, **a string
of up to about 800 ASCII characters is safe on both platforms**; Android
additionally accepts anything up to its flat 1024-UTF-16-unit cap. Don't
publish an exact iOS character cutoff beyond that: on the observed beta3
binary, a value in the 800–1024 range was kept on-device even though the
SDK's own archive-size check, and the archive math itself, both said it
should be dropped. That gap was reported to the iOS SDK team, who were still
looking into it at the time of writing. State the ~800-character safe
boundary and Android's 1024-unit limit in your own docs; don't promise
anything more precise for iOS strings in that band.

### 3.6 Android's persisted copy is not the in-memory copy

- [ ] **3.6.1** If Android exposes two read paths for the same data — an
      in-memory getter, and a "read everything back" call that mirrors what a
      report will actually contain — always read the second one when the
      answer needs to match the bundle. The persisted copy stores a
      fractional number as a 32-bit float, so `0.1` reads back as
      `0.10000000149011612`: exactly what the report shows, and not what a
      caller who only checked the in-memory copy will see.
- [ ] **3.6.2** Document the widening on the setter itself, not only in a
      test. It is a permanent platform difference (iOS stores the value as a
      double and reads back `0.1` unchanged), not a bug that will go away.

### 3.7 An empty user identifier means "clear"

- [ ] **3.7.1** Map an empty string to whatever each platform uses for "no
      identifier" before crossing. Don't assume the two platforms already
      agree: one may treat `''` as a clear on its own, and the other may store
      it verbatim and simply omit it from the report — make the wrapper's
      empty-string handling produce the same outcome on both.
- [ ] **3.7.2** Map both `null` and `''` back to "no identifier" on read, on
      both platforms.

---

## Part 4 — Lifecycle events

- [ ] **4.1** Implement `onLifecycleEvent(name, data)`. Both SDKs dispatch **by
      name**, prefixed `com.bugsee.lifecycle.`. There is no per-platform enum to
      map, and iOS's `BugseeLifecycleEventType` is the *app-facing delegate*
      channel — not yours. Its raw values have been renumbered between releases.
- [ ] **4.2** Strip the prefix once, natively, so your managed payload matches
      your managed type.
- [ ] **4.3** **Forward an unrecognised name unchanged.** A newer SDK adding an
      event must reach a subscriber through an older wrapper. Silently swallowing
      it is how a whole feature goes missing with no error anywhere.
- [ ] **4.4** Events arrive **off the main thread** on both platforms. Android
      reads the wrapper when it dispatches, so an event fired before `setWrapper`
      is lost — one more reason for Part 2.
- [ ] **4.5** These carry the report id: `Before/AfterReportAssembled`,
      `ReportAssemblyFailed`, `Before/AfterReportUploaded`, `ReportUploadFailed`,
      `ReportUploadFailedWithFutureRetry`. `Before/AfterReportShown` carry an id
      too: on iOS it is the request id, which equals the report id
      (`BGSReportingRequestImpl.m:92`); on Android (`BugReportingActivity.java:142,421`)
      it may be a request id rather than the report id — INFERRED, so do not join
      on it. iOS `Before/AfterFeedbackShown` never reach the wrapper.
- [ ] **4.6** Derive status transitions from these events rather than seeking a
      second one. Android has **no** status listener, and iOS's
      `bugseeDidChangeStatus:` belongs to the app's own delegate — taking it
      steals it from the app. Only `Launching`/`Launched`/`Stopping`/`Stopped` are
      transitions; everything else must report no status change.

### 4.7 The event is not the thing

**Trap, cost: two wrong bug reports against two SDKs.**
`RelaunchedAfterCrash` comes from `ApplicationExitInfo`. It fires whether or not a
crash **report** exists. Reading it as proof of a report is how the reference
implementation concluded — wrongly, twice — that report handlers never run after a
restart.

- [ ] **4.7.1** Never treat a lifecycle event as evidence that a report exists.

---

## Part 5 — The wrapper channel

A wrapper captures logs, network events and breadcrumbs in its own runtime and has
to hand them to the SDK. Sent through the public `Bugsee.log`, a host
`console.log` is recorded as `source: 4` — "the app called `Bugsee.log()` on
purpose" — and on iOS the public flag can skip the customer's log redaction. The
channel is the private route that carries attribution and always filters. The
contract is [`sdk/wrapper-channel/`](../wrapper-channel/); this Part is the order
to implement it in and the places it bites.

### 5.1 Receive it, store it, keep the latest

The channel arrives **synchronously inside `setWrapper`**, through
`onWrapperChannelAvailable` (iOS `onWrapperChannelAvailable:`) — not at launch.
Android calls it under the registration lock.

- [ ] **5.1.1** Store the channel first thing, in a `volatile`/atomic field, and
      return. Flush anything you buffered **after** `setWrapper` returns, never
      from inside the callback.
- [ ] **5.1.2** Register from one thread. Part 2 already puts the first
      registration in native code; keep the later identity refinement (2.4.2) on
      the same thread or behind your own lock. Concurrent registration can
      deadlock on Android and leave a superseded channel stored on iOS.
- [ ] **5.1.3** Re-registering the wrapper that is already current is a **no-op**
      on both platforms: no new channel, no second callback. "Current" is reference
      identity, never `equals` / `isEqual:`. If your callback threw before storing,
      recover with `setWrapper(null)` then `setWrapper(w)`.
- [ ] **5.1.4** Holding a channel does not mean the SDK is running. Calls before
      launch, after `stop()`, or between a stop and a relaunch are dropped
      silently, not rejected.

**Trap: the superseded channel.** A *new* wrapper instance always gets a fresh
channel and retires the old one, which then accepts calls and drops them. iOS
reports a stale-channel use once per process after a 5 s grace; **Android says
nothing**. A wrapper that keeps the first channel it saw goes quietly deaf the
first time identity is refined. Always replace the stored channel with the one
that arrived last, and store it where your forwarders read it, not only on the
wrapper instance. The reference implementation's `setWrapperInfo` builds a new
wrapper every time, so it always receives a fresh channel.

### 5.2 Logs

`log(tag, message, level, source)` has **no filtering flag**. Everything on the
channel goes through the customer's log filter natively.

- [ ] **5.2.1** Pass `Custom` for host-runtime output. The accepted sources are
      `Custom`, `WebView`, `StdOut`, `StdErr` and `Unknown`; anything else is
      recorded as `Custom`, and the substitution is reported once.
- [ ] **5.2.2** Resolve a missing source to `Custom` in the bridge.
      **Trap:** iOS reads a nil source as 0, which is `Unknown` and is accepted
      without a word; Android maps a null to `Custom`. The same call gets two
      attributions.
- [ ] **5.2.3** `tag` reaches Android only; iOS drops it. Put nothing in it that
      must survive on both.
- [ ] **5.2.4** Filter in one place. If your runtime also runs the customer's
      filter before forwarding, the callback runs twice on one line. The reference
      implementation filters natively only.
- [ ] **5.2.5** If the line is not handed over at the moment it was logged — you
      filter, batch or queue first — use the overload that takes the time
      (`log(tag, message, level, source, timestampMillis)` on Android from `v7.5.0`;
      `logWithTag:message:level:source:timestamp:` on iOS from 7.0.0, per its `BugseeSPI.h`)
      and pass the time the line was **produced**. Otherwise it is stamped when
      you finally call, and lands after lines logged later.
      **Trap: the clock.** The value is on the SDK's clock, not `Date.now()`.
      Read `channel.currentTimeMillis()` when the line is produced.
      On **Android** that clock is wall time derived once from a monotonic base, so it
      does not follow a device-clock adjustment, and an offset kept between it and
      your clock goes stale when the device clock is adjusted (you are not told when
      that happens): if you keep one, re-read it often, or fall back to 5.2.6. A value
      from `Date.now()` is a different base there: it can be in the future (recorded
      as now) or before the session (recorded as the session start), and either looks
      fine in a test that only checks the call returned.
      On **iOS** the SDK clock is the SDK's **wall clock in epoch milliseconds**
      (`currentTimeMillis` returns `BugseeGetSdkTimeMs()`, which is
      `BugseeGetCurrentTimeStampMs()`: the Core Foundation absolute time converted to
      the Unix epoch and to milliseconds, not seconds since 2001), the clock the SDK
      stamps its own lines with. A device-clock adjustment moves your lines and the
      native lines together. `Date.now()` is the same epoch and unit there but a
      different reading of it, and the SDK clock does not protect against an
      adjustment.
- [ ] **5.2.6** Pass `TIMESTAMP_NOW` (`-1`) when you do not know the time or cannot
      read the SDK clock. The SDK stamps it with its own "now": on Android that clock
      is derived from a monotonic base, so a device-clock adjustment cannot push the
      line out of the recording; on iOS it is the wall clock (see 5.2.5), the same one
      the native lines use. Any negative value means the same (verified on iOS in bugsee-cocoa `main`,
      `BGSWrapperChannelImpl.m` `boundedTimestamp:`: negative or later than now
      becomes now; the 7.0.0 source was not diffed). Do not invent a time from your own clock to avoid it. Resolve a
      missing or non-finite time to `-1` in the bridge, as 5.2.2 does for `source`: a
      runtime that reads an absent number as `0` hands the SDK a real, very old time,
      which is recorded at the session start, not now. (A time zone change is not the
      risk: both clocks are epoch-based. On Android a device-clock adjustment is.)
- [ ] **5.2.7** (needs the check in 5.2.8.) A line that carries a time is bounded to
      the session, not dropped: one older than the session start is recorded **at**
      the session start, so a burst of old lines clusters there (verified on iOS in bugsee-cocoa
      `main`, `BGSCaptureDataProviderLog.m` `timestampBySessionStart:`; the 7.0.0 source was not diffed). The SDK cannot be
      asked what is stale (no session start is exposed). Decide for **pre-launch
      output** — host lines your wrapper holds before `Launching` — and say it in the
      bridge:
      - **Keep it** (the usual choice; early `console.*` output is why the channel
        exists). Stamp each line with `channel.currentTimeMillis()` as it is
        produced and submit it once the channel accepts `log` (`Launching`, 4.6).
        The lines are recorded at the session start as a burst. Use the stamp, not
        `TIMESTAMP_NOW`, which would give them the time you submit them.
      - **Drop it.** Discard the queue when `Launching` arrives, before submitting
        anything. Stamping is then only for lines produced after that point.
      The same choice applies after a stop/relaunch. Take any boundary of your own
      with `channel.currentTimeMillis()`, not your clock (on Android a device-clock
      adjustment makes your clock wrong against the line times; on iOS both move
      together); lifecycle events are delivered off the main thread, so it trails the
      real start slightly. The report is not re-sorted: a reader must order by
      `timestamp`.
- [ ] **5.2.8** The five-argument `log` **and** `currentTimeMillis()` do not exist on
      SDKs older than the release that adds them (Android before `v7.5.0`; iOS before
      7.0.0, where `-respondsToSelector:@selector(currentTimeMillis)` is the check
      the `BugseeSPI.h` header gives), and the interface's `default` body does not
      help a caller. Check the resolved
      SDK version (or look the methods up reflectively) before using 5.2.5–5.2.7.
      Where the check fails, there is no SDK-clock stamp: submit through the
      four-argument `log` (the line is stamped when you submit, so held pre-launch
      output arrives as a burst at the session start) or drop the queue per 5.2.7.
      Never fill the gap with `Date.now()` or a made-up value.

### 5.3 Network events and breadcrumbs

- [ ] **5.3.1** Build the object with the public `getExchangeFactory()` and submit
      it through the channel. The factory stays public; the channel carries the
      attribution.
      **Trap: iOS 7.0.0-beta3 `createNetworkEvent` always returns nil.** Do not
      call it on that pin. Mint `+[BugseeNetworkEvent eventWithID:HTTPmethod:…]`
      and still submit with `requiresFiltering = true` (5.3.2). A wrapper that
      follows the factory and gets nil submits nothing, and a test that only
      checks the wrapper method returned still passes.
- [ ] **5.3.2** Pass `requiresFiltering = true` to `addNetworkEvent`.
      **Trap:** on Android `false` skips **both** the customer's network filter
      and the built-in `NetworkDataSanitizer`, so headers, query parameters and
      bodies ship unredacted.
- [ ] **5.3.3** During `Launching`, iOS accepts `log` and breadcrumbs but
      **drops** `addNetworkEvent` (`Bugsee.m:1967`); Android accepts all three. If
      early network events matter to you, hold them until `Launched` (4.6).
- [ ] **5.3.4** Do not assume the SDK sees your framework's HTTP client.
      Android instruments OkHttp only when `bugsee-android-okhttp` is on the
      classpath, at the same version as `bugsee-android`, and the Gradle plugin
      adds that artefact only when the app **directly** declares
      `com.squareup.okhttp3`. A framework that pulls OkHttp in transitively is
      not captured, and the build is green. iOS's NSURLSession capture does not
      see a client that does not use NSURLSession — React Native's `fetch` is
      the observed miss. Record those calls with `addNetworkEvent` (5.3.1,
      5.3.2). On the beta3 pin that means the public initializer, not
      `createNetworkEvent`. Do not add a second patch of the framework client
      beside a native one that already sees it.
- [ ] **5.3.5** Breadcrumb levels are two enums. Map by name in the managed
      layer. Do not pass an Android integer through to iOS: every value 1–5
      is accepted, and the meanings are inverted. The wire values are the
      shared lowercase names; the integers are in
      [`sdk/reporting/platforms/ios.md`](../reporting/platforms/ios.md).

      | Name | Android 7.3.0 `Breadcrumb.Level` | iOS `BugseeLogLevel` |
      |---|---|---|
      | debug | 1 | 4 |
      | info | 2 | 3 |
      | warning | 3 | 2 |
      | error | 4 | 1 |
      | fatal | 5 | no rung — store as error (1) |

      iOS verbose (5) is not a managed name. A stored verbose reads back as
      `debug`. Reject an unknown name before it crosses. Extract both tables
      from the SDKs so a later renumber fails a test.

- [ ] **5.3.6** Breadcrumbs: when your runtime has already run the customer's breadcrumb
      filter, call `addBreadcrumb(breadcrumb, requiresFiltering = false)` so the SDK
      does not run it a second time. It exists on Android from `v7.5.0` and on iOS from
      7.0.0 (`+[Bugsee addBreadcrumb:requiresFiltering:]`); on an older SDK send the
      one-argument form, which runs the SDK-side filter. A filter that lives only in
      your runtime must still run there (skipping it would send the crumb unredacted).
      **Trap: `false` skips every app filter, not only your runtime's.** If the app
      also set a native breadcrumb filter (`setBreadcrumbFilter`), `false` skips it too,
      and the crumb is recorded without that redaction. Send `true` (or the
      one-argument form) when the native filter must run.
      **Trap:** `false` waives the part-window check, and iOS 7.0.0 does not clamp the
      timestamp on that path (Android does). By platform:
      **iOS** — the breadcrumb timestamp is epoch **milliseconds** carried in an
      `NSTimeInterval` (bugsee-cocoa `BGSExchangeFactory.m` stamps it with
      `BugseeGetCurrentTimeStampMs()`), despite Foundation treating that type as
      seconds, so a value in seconds is persisted unchanged as a far-past time on the
      `NO` path. Stamp the crumb with
      `-[BGSWrapperChannel currentTimeMillis]` when it is produced, replace a zero,
      negative or later-than-now time with that clock, and pass any other time as is
      (same unit, no conversion).
      **Android** — pass a valid in-range time as is (stamped from
      `channel.currentTimeMillis()` when the crumb is produced) and pass `0` for a
      zero, negative or later-than-now time, so the SDK stamps it; do not substitute
      `Date.now()`, which recreates the out-of-session case the SDK clamp prevents.
      **If the filter comes from `getBreadcrumbsFilter()`** (wrapper-filters, not yet
      shipped), do not send `false` at all: what it does to that filter is undecided
      ([wrapper-filters](../wrapper-filters/README.md)). See
      [`addBreadcrumb` and `requiresFiltering`](../wrapper-channel/README.md#addbreadcrumb-and-requiresfiltering).

### 5.4 The filter runs on your thread

The customer's filter is invoked on the thread that called the channel, and its
decision comes back asynchronously: Android a `Callback1` with a 10 s timeout
that drops the event and warns once, iOS a run-once decision block with no
timeout. See [calling the channel safely](../wrapper-channel/#calling-the-channel-safely-thread-exceptions-and-a-filter-that-never-replies).

**Trap: deadlock on the runtime thread.** For a wrapper that thread is its
runtime's — the JS thread in React Native. A filter that blocks it, or a filter
bridged into that same runtime and awaited synchronously, never returns.

- [ ] **5.4.1** Never block the calling thread waiting for a filter decision, and
      never call the channel while holding a lock the filter might need.
- [ ] **5.4.2** Guard the call site. On Android a throwing filter propagates to
      your thread; on iOS it is swallowed and the line is dropped.

The 10 s figure above is the filter that runs because **you** called the
channel. The filter you install so the SDK can ask you about a line **it**
captured is 5.5, and it does not share that timer.

### 5.5 The console echo, and the filter you install

Under a debug build the SDK captures the process log. If you also forward the
managed console into the channel, the same call arrives twice: once as your
`Custom` line, once as the native echo of that forward (logcat, stdout,
stderr).

The native filter stays installed when the app has set no callback. It drops
the echo and returns every other line at once. Removing the callback does not
remove the filter. While a callback is installed, a missing listener still
drops the line: that is the redaction boundary. With no callback, a missing
listener keeps the line.

- [ ] **5.5.1** Drop the native echo of a line you already forwarded, before the
      user's callback runs. The managed forward still happens, in debug and in
      release. The native side is the only place that can drop equal text.
- [ ] **5.5.2** Drop that echo once. A later line the app wrote with the same
      text is a different line. The echo is the stdout/stderr copy, not every
      future match.
- [ ] **5.5.3** A line the user has protected is kept even when the text
      matches. Check protection before the equal-text drop.
- [ ] **5.5.4** Subscribe the managed listener, then turn the native filter on.
      The other order drops whatever arrives in the gap. On iOS that gap
      request stays in the pending table until the process dies. Nothing
      forgets it. Leave the subscription in place when the callback is
      cleared: clearing it is what stops native from asking.
- [ ] **5.5.5** A filter that does not answer drops the line. Do not pass the
      original through when the callback throws, hangs, or misses its deadline.
      Failing open leaks the value the filter existed to remove.

**The deadline depends on the provider. Copying the log timer onto the others
drops lines the SDK is prepared to record.**

| Provider | Android | iOS |
|---|---|---|
| Log, network | The SDK recycles the pooled entry at 10 s and drops the event if the callback never runs. Forget the pending request **strictly earlier** (the reference wrapper uses 9 s) and do not call the callback. A reply after the recycle must not write the entry: a pooled entry reused for another line with the same text still looks borrowed. Forgetting the request discards the answer. It does not pass the line through. | The provider does not recycle the event, so a late reply still records. There is no timer. A timer that completes the decision with nil drops an event the SDK would still record. |
| Breadcrumb | The pool (40 entries) is **not** recycled on a 10 s timeout. 7.3.0's breadcrumb provider has no such constant. An unanswered filter is not recorded, and a late reply still writes the same entry. A timer that then passes the original crumb, or completes the callback with nil while the SDK is waiting, either leaks the crumb or drops one the SDK would record. | No timer. A late decision still records. |

- [ ] **5.5.6** Give the log and network round trip a deadline inside the SDK's
      10 s, and do not add one to breadcrumbs or to the iOS decision.
- [ ] **5.5.7** Do not add a second, shorter timer on `addNetworkEvent`. The
      network provider already has the SDK's drop.

### 5.6 A fire-and-forget call is queued; a call that returns a value is not

**Trap, cost: a filter that is off for exactly the line it was meant to
protect, one run in three.** Many bridges run calls that return nothing on a
separate queue and calls that return a value inline on the caller's thread.
Then a later value-returning call **overtakes** an earlier void one, and
program order is no longer execution order. React Native is the instance:
codegen marks a method synchronous when its return type is neither `void` nor
a promise, and queues the rest on the module queue (iOS the shared TurboModule
queue, Android the native-modules thread). Any bridge with a "post" and a
"call" flavour has the same shape: Flutter method channels against FFI,
Unity's `UnitySendMessage` against a direct P/Invoke, a Capacitor plugin call
against a direct bridge, a KMP `suspend` against a plain function.

It shows up wherever one managed turn does **install, use, change**:

- A filter is cleared, a redactor installed, a line added and the redactor
  restored. The queued clear lands after the add, so the add records with no
  filter installed and the secret is kept.
- A network or log filter is installed and a request or a `console.log`
  follows on the next line. The queued install lands after it, so the request
  is captured before any filter exists.
- A console echo is noted and the line is written. The queued note lands after
  the native reader has already seen the line, so the echo is not credited and
  the filter runs twice (5.5).

A lock on the native side does not fix this. It serialises the two calls and
does not order them.

- [ ] **5.6.1** List every call that changes **state another call reads**, and
      sort each by what its native side does. **Lock-only setters** (a filter
      enable, the console echo note) take a native lock and touch no UI. Make
      each the same kind as the calls that read it. In the reference wrapper
      that is a returned boolean on spec, mock, Android and iOS, so the call
      runs inline on the JS thread in program order. Setters that **need the
      main thread** (appearance, span and transaction setters) are 5.6.2a's
      case: returning, with a synchronous hop. 5.6.2 is for the few calls the
      reference left queued.
- [ ] **5.6.2** **Calls the reference left queued.** `setSecureRectangles` and
      `setSecureRectanglesOnSurface` are `void` in the spec. Their body is a
      lock-protected store write (6.5) with no main hop on either platform, so by
      5.6.1's own rule they could return a value. The one hop is an asynchronous
      `BGSRNRunOnMain` on iOS, after a main-surface publish, that records the
      React root's origin; it is not what orders the publish. `startBlackout` and
      `endBlackout` are `void` too: iOS runs them through the asynchronous
      `BGSRNRunOnMain`, Android calls `Bugsee.startBlackout()` directly on the
      native-modules thread. The result is a residual ordering risk: a later
      JS-thread call can overtake the queued publish or blackout, so the next
      capture pulls the previous rectangles. The reference's ledger recorded it as
      medium-low and open. Do not copy the queuing as if it were required, and do
      not add a main hop to a store write. If you need the order, return a value
      from the lock-only publish; for blackout, decide the same way as 5.6.2a.
- [ ] **5.6.2a** **What the reference did for the main-thread setters, and its
      cost.** `setAppearanceColor`, `getAppearanceColor`, the span setters
      (`spanSetName`, `spanSetAttribute`, `spanSetStatus`, …), `spanFinish` and
      `startTransaction` return a value, so codegen runs them on the JS thread
      in program order, and each calls `BGSRNRunOnMainSync`. That helper runs
      inline on main and otherwise `dispatch_sync`s onto it. A span setter stays
      ordered with `finish` (13.6), and a set is visible to the next get. **Do
      not queue these** to avoid the hop: a queued setter followed by an inline
      `finish` or `get` reorders, which is the 5.6 race.

      The cost of the hop is real but bounded. The runtime thread blocks until
      main is free, so a busy main thread delays the runtime, and a late `vh`
      reply (7.7) misses its budget. It does **not** deadlock with a `vh`
      request. The reference's `requestData` (`BGSRNDataRequestBridge`) runs on
      main, reads UIKit once for the origin, emits to JS and **returns**. The
      reply arrives later from the module's queue or a 450 ms deadline timer on a
      queue off main (7.4, 7.5). Main never waits on the runtime there.
      **Do not wait on the runtime from main inside `requestData`.** A wrapper
      that blocks main until JS answers deadlocks with any `MainSync` setter,
      and with `secureSurfaceOrigin`'s own `BGSRNRunOnMainSync`. Answer
      asynchronously (7.7).
- [ ] **5.6.3** Before making a setter synchronous, check what it takes on the
      native side. The reference's filter setters only take `@synchronized`
      locks on iOS, so they need no main hop at all. A setter that calls into
      UIKit needs one, and then 5.6.2a applies.
- [ ] **5.6.4** Test the dispatch model, not the native call. Read each method's
      return type **from your spec file**, replay the queued-versus-inline order
      the device logged, and watch the test fail with the type changed back to
      void. A native unit test sees one call at a time and cannot see this.
- [ ] **5.6.5** A sync call on every console line has a cost (about 8 µs in the
      reference when echoes are never consumed). Every cap on the echo table fails
      toward a second filter call, never a lost line; keep it that way.

*Reference implementation:* [#47](https://github.com/bugsee/bugsee-react-native/pull/47) (console echo credit, 3 of 7 Android
runs ran the filter twice before the fix, 10 of 10 once after), [#51](https://github.com/bugsee/bugsee-react-native/pull/51)
(breadcrumb filter: 7 of 20 simulator runs failed, 0 of 30 after) and
[#52](https://github.com/bugsee/bugsee-react-native/pull/52) (`setNetworkFilterEnabled`, `setLogFilterEnabled`).

---

## Part 6 — Secure rectangles

For a cross-platform app this hook is the **only** privacy channel that works.
`addSecureView` and friends are unusable: the whole UI is one host view, so there
is no secure view, fragment or `FLAG_SECURE` window to attach to.

The same set feeds the video mask, the report screenshot **and the input
hit-test** — a wrong rectangle leaks tap coordinates, not just pixels.

### 6.1 The buffer

`[version, count, l, t, r, b, ...]`. Android returns `int[]`; iOS returns
`NSData` of little-endian `int32`.

- [ ] **6.1.1** `r` and `b` are **exclusive**. Degenerate rectangles are ignored.
- [ ] **6.1.2** Round fractional edges **outward** (floor `l`/`t`, ceil `r`/`b`).
      Rounding to nearest leaves a sub-pixel strip visible along an edge — which
      is where text sits.

### 6.2 The version contract

The SDK **pulls** this and re-reads the rectangles only when the version
differs. iOS polls once per captured frame and once per report screenshot (at
least 100 ms apart when idle), and polls display 0 only.

- [ ] **6.2.1** Any change **must** move the version. A stale version keeps
      redacting the old region and records the new one in the clear.
- [ ] **6.2.2** A no-op write must **not** move it, or the SDK re-reads every frame.
- [ ] **6.2.3** Version **per display** — the freshness comparison is per display.
- [ ] **6.2.4** Mutation-test it: hold the version constant across a change and
      confirm your tests fail.

### 6.3 Units — read this twice

**Trap, cost: a shipped privacy defect.** The two SDKs currently take **different
units**: iOS points, Android physical pixels. Most managed runtimes measure in
density-independent units, which equal iOS points and are **not** Android pixels.
Publishing unconverted values on a 3× Android device redacts **one third** of the
intended area — and still looks like it is working.

- [ ] **6.3.1** Scale to the target platform's unit **before** rounding outward.
      Rounding first reintroduces the sub-pixel gap.
- [ ] **6.3.2** Read the scale per call, not once. It changes with display
      configuration.
- [ ] **6.3.3** Write the platform check so a wrong value would fail — mock a
      non-1 scale on iOS, not 1, or the test passes whether or not the check exists.

> **Undecided.** Unifying the unit has been asked for; nothing is in flight
> (specs PR #28 records this). **Convert per platform, and assume you must keep
> doing so.** Unification could only remove a conversion, so a wrapper written
> this way stays correct either way.

### 6.4 Ownership

- [ ] **6.4.1** Publish **immutable snapshots**. A buffer rewritten from another
      thread while the SDK reads it is a use-after-free.
- [ ] **6.4.2** Store the set **outside** the wrapper object. The wrapper is
      replaced mid-session when you refine identity; regions must survive that,
      or the app is recorded unredacted until it next republishes.

### 6.5 One registry, keyed per owner, publishing the per-display union

More than one thing wants to redact a region on the same display at once — a
one-off imperative call and any number of live secure components — and they
must not be able to clobber each other.

- [ ] **6.5.1** Key every publisher by an owner id (one key per manual/
      imperative call, one token per component instance) and a display. Each
      owner stores only its own rectangles.
- [ ] **6.5.2** Publish the **union** of every owner's rectangles for a
      display, and cross the bridge only when that display's union actually
      changes. The **first** publish for a display always crosses, even when
      it is empty — a consumer that dedupes against "nothing published yet"
      the same way it dedupes against "the same set published again" will
      never send an all-clear.
- [ ] **6.5.3** An owner disposing (a component unmounting, a manual call
      being cleared) removes only its own entry and republishes the rest. It
      must never clear another owner's regions.

### 6.6 Measure before the first paint, then keep measuring

A rectangle measured once and never rechecked goes stale the moment its
content moves — under a scroll, a layout change, a rotation — and a stale
rectangle **leaks** the region that moved into view. It does not merely
redact the wrong place.

- [ ] **6.6.1** Take the first measurement before the first frame paints (a
      pre-paint layout hook, not an on-paint/on-layout callback alone — a
      layout callback does not fire when an *ancestor* scrolls, only when the
      node's own layout changes).
- [ ] **6.6.2** Re-measure on a timer while mounted, independent of layout
      events, at least as often as the SDK pulls. The SDK pulls roughly every
      100 ms (about 107 ms was measured on Android 7.3.0), so a ~100 ms
      interval only keeps pace with it; it is not ahead of it. A rectangle
      that moves between two measurements is exposed for up to one interval
      (record this under 6.6.4). The timer is cheap enough to run continuously.
- [ ] **6.6.3** On any measurement failure, keep the last published rectangle
      rather than clearing it — **fail closed**. Log once; never throw.
- [ ] **6.6.4** Record, and accept, the residual exposure this design leaves:
      at most one re-measure interval plus the SDK's own pull lag during a
      fast scroll, and the unpublished window between mount and the first
      successful measurement. Both are real and both are small; no
      client-side timer closes them completely.

### 6.7 Android's display origin moves under you — refresh it independently of a publish

On Android, the rectangles need one more offset before they're correct: the
root view's own on-screen origin, which shifts with system-UI state (an
edge-to-edge / immersive layout toggling on or off moves it) and, on some
devices, with split-screen or a floating window.

- [ ] **6.7.1** Don't refresh the origin only when a rectangle publish
      happens. A window can move without any rectangle changing, and an
      origin refresh coupled only to publishes then serves a stale origin —
      the rectangle looks correct in the wrapper's own bookkeeping and is
      wrong on screen.
- [ ] **6.7.2** Drive the origin refresh from the SDK's own pull of the
      rectangles instead (throttled to that pull's cadence), so it stays
      correct regardless of what last triggered a publish.
- [ ] **6.7.3** Test this under the layout mode that most exposes a missing
      origin — edge-to-edge / immersive **off**, where the origin is furthest
      from zero — not just the default. A full-bleed default layout can hide
      a missing-origin bug completely, because the origin there happens to be
      `(0, 0)`.

### 6.8 A second native surface has its own origin, and its own lifetime

**Trap, cost: a secure view recorded in the clear.** 6.7 assumes one root. A
modal, a dialog, a bottom sheet, a popover and a secondary window are each
**their own native surface**, and the host framework places their content from
the surface's origin, not from the activity's. A rectangle measured inside one
and moved by the root's origin is served in the wrong place, and the real
region is recorded unredacted. It passes any test that stays on the main
screen. React Native's `<Modal>` is the instance; the same applies to a
Flutter route in its own window or a Compose `Dialog`.

- [ ] **6.8.1** Key every rectangle by the **surface** it was measured in, as
      well as by owner and display (6.5). Take the surface identity once per
      mount from the framework's own tree, with no native call.
- [ ] **6.8.2** Know each surface's origin rule. Android's modal root
      (`DialogRootViewGroup`) uses its plain `locationOnScreen`: Fabric measures
      its content from the modal's own root, with no viewport offset. Only the
      activity's root view (`ReactRoot`) uses `onScreen − viewportOffset`. On iOS
      each modal, `pageSheet` and `formSheet` included, is its own lane and its
      origin is the presented view's origin in the window, read **at pull time**.
- [ ] **6.8.3** Apply the origin natively at pull time, not at publish (6.7.2).
      The managed side asks for an origin at most once per surface; asking per
      node took the view-tree walk from about 84/21 ms to 210/170 ms on the
      reference device in the first port.
- [ ] **6.8.4** **Fail closed on an unknown origin.** A lane whose origin has
      not been read yet, the main lane included, is served as **one
      display-bounds rectangle** until it is. The cost is a few black frames at
      the first publish. A forgotten surface makes its lane unknown again.
- [ ] **6.8.5** Make surfaces claim and release their lane at runtime, and ignore
      a write from a lane that has been released or superseded. A stale publish
      from an old runtime that lands after the new runtime's claim fails closed
      until restart (rare, recorded).
- [ ] **6.8.6** On iOS, resolve the surface through the **per-runtime** view
      registry (`viewRegistry_DEPRECATED` on React Native), not a lookup that
      assumes a single global runtime (6.8.7).
- [ ] **6.8.7** **Assumption to state in your docs: one JS (managed) runtime per
      process.** The bridges are single-slot. A second host (a second
      `ReactHost`, a second Flutter engine) drops the first's surface lanes. A
      runtime reload (expo-updates, CodePush) must drop the old runtime's lanes
      so that the whole screen is not left masked.
- [ ] **6.8.8** Clamp every served rectangle to the display. **SDK finding to
      raise with the Android SDK:** `hideRects` clamps writes to the buffer, but
      not a rectangle's **right edge** per row.
- [ ] **6.8.9** Prove it against an independent ground truth. Find each secure
      view in a screenshot taken **outside the SDK** (`uiautomator` on Android,
      `simctl io screenshot` on iOS) by its colour, then count that colour in the
      report screenshot and in every video frame (10.7). Choose the cases that
      fail the old code: a status-bar-translucent modal with edge-to-edge **off**
      on Android (8128 leaked pixels before) and a `pageSheet` on iOS (17760).

*Reference implementation:* [`bugsee-react-native#48`](https://github.com/bugsee/bugsee-react-native/pull/48), approved after
three review rounds. Reload with a modal open, on both platforms, and confirm
the next recording is not masked.

---

## Part 7 — Data requests (`requestData`)

`requestData` is the **one required behavioural method** on the wrapper — no
`default` on Android, no `@optional` on iOS.

- [ ] **7.1** Always answer. Silence costs the SDK the whole budget. An unknown
      type answers `null`. Never throw.
- [ ] **7.2** Only one flow exists today: **`vh`**, the managed view hierarchy.
- [ ] **7.3** Reply is a `String` (JSON), stored byte for byte. The SDK does not
      parse or redact it — **privacy is entirely yours**. No text content, no
      free-text labels on nodes the app marked secure. Watch your "stable
      identifier" field: it is the one people fill with user-visible text.
- [ ] **7.4** Budget is **500 ms**, timed from when `requestData` **returns**.
- [ ] **7.5** Called on the **main thread**. If your runtime is off the main
      thread, your reply is necessarily asynchronous — see 7.7.
- [ ] **7.6** `bounds` are `[x, y, width, height]` in **screen** coordinates, in
      the unit of that platform's native tree (see 6.3). Window-relative is wrong:
      they differ under split-screen and with an offset host view.

### 7.7 Asynchronous replies

Both SDKs now hold the report snapshot for the reply, bounded (Android from 7.3.0,
`bugsee-android` #120: the 500 ms budget plus a 250 ms cap). An asynchronous reply
lands in the report it was taken for, with two exceptions that fail silently:

**Trap: Android, snapshot created on the main thread.** Waiting there would block
the looper that both the budget and a main-thread reply need, so Android does not
wait (`BugseeCaptureDataProviderViewHierarchy.java:164`). An async reply lands in
the **next** report; a synchronous one is still captured.

**Trap: iOS backoff.** After 3 consecutive `vh` timeouts iOS cuts the budget to
**50 ms** until the next capture start, and only an in-time reply restores 500 ms.
A reply that is merely slow — a hop to a busy JS thread — starves itself.

- [ ] **7.7.1** Answer within the budget or answer `null`. A late reply is
      discarded **and** pushes iOS into the 50 ms budget for every later report.

### 7.8 Answer `vh` from your framework's own tree — the native tree is not what a developer needs

The native SDK's own view tree (Android views / iOS `UIView`s) is close to
useless for debugging a cross-platform app: its class names are the
platform's own generic view types with no relation to the component or
widget a developer wrote, and most cross-platform renderers flatten several
framework nodes into one native view, or the reverse. Answer `vh` from a walk
of **your own framework's tree** — its own component/widget/fiber graph —
never from anything the native SDK can already see. The React Native wrapper
walks the React fiber tree; the same shape applies to a Flutter element tree,
a KMP composition, or any other framework with its own internal node graph.

**Trap.** If your framework exposes no supported way to reach its own tree,
don't reach for whatever private global happens to work today (a devtools
hook belongs to devtools, not to you). An explicit, opt-in root wrapper
component that anchors your walk is safer than an internal hook, even though
it costs every app one extra line of integration.

- [ ] **7.8.1** Confine every read of framework internals to **one module**.
      Everything downstream — the walk, the payload builder — works only
      against a small interface you define yourself, so a framework version
      bump touches one file, not the whole feature.
- [ ] **7.8.2** Guard those internals in CI, **per supported framework
      version**, against a real vendored copy of each version — not a string
      search that a comment, an unrelated mention, or the wrong call path can
      satisfy. Pin the actual mechanism you depend on (for example, "this
      callback fires synchronously"), not merely a name's presence: a check
      that only confirms a symbol is *mentioned* still passes when the one
      call path you actually use has changed underneath it.

**Privacy: read only what identifies a node, never its content.**

- [ ] **7.8.3** Read identifier-like props only — your framework's equivalent
      of an accessibility id or a test id — and nothing else. Never read text
      content, and never read an arbitrary prop bag: a generic "dump every
      prop" implementation is a text leak waiting to happen (a developer's own
      debug value, a list key, anything free-text a node happens to carry).
- [ ] **7.8.4** Secure marking propagates to every descendant: everything
      inside a node marked secure must be emitted with **no** identifier
      fields at all, not merely flagged secure while still carrying its id.
      The same applies to a subtree the framework says is hidden/offscreen —
      emit nothing identifying from it, ever.
- [ ] **7.8.5** **Fail closed on every privacy decision — and in the
      direction that decision demands, not a single generic default for
      both.** If the check for "is this a secure boundary" throws, treat the
      node as secure (fail toward *more* redaction). If the check for "is
      this hidden/offscreen" throws, or the signal it reads doesn't match the
      shape it expects, treat the node as hidden and drop it (fail toward
      *less* content). A blanket catch that returns the same value for both
      questions gets one of the two backwards.

**Robustness: this code runs on every capture, on an app you don't control.**

- [ ] **7.8.6** Never throw. Wrap each call into framework internals — a name
      lookup, a measurement, a prop read — individually, so one bad,
      unrelated node degrades only that node. A single `try/catch` around the
      whole walk that discards everything found so far the moment one deep
      field throws is not good enough, and is worse than it looks: it turns
      one hostile or merely unusual node into the loss of the entire payload,
      on every future capture, for as long as that node exists.
- [ ] **7.8.7** Walk **iteratively**, not recursively. A real user tree is
      routinely deeper than your test fixtures, and a long run of nodes that
      don't count toward your own depth limit (transparent wrappers,
      fragments, providers) can exhaust the call stack before any of your own
      caps ever trigger.
- [ ] **7.8.8** Be **cycle-safe**, tracked independently of how many nodes
      you've emitted. A malformed or adversarial tree walked without cycle
      detection loops forever even while emitting nothing.
- [ ] **7.8.9** Bound the walk on **all** of: wall-clock time, emitted-node
      count, depth, and total nodes **visited** (not just emitted). A wide
      fan-out of nodes you never emit — secure subtrees, transparent
      wrappers — can exhaust a time or visit budget well before your
      emitted-node cap does, so the visited-node cap needs its own number,
      larger than the emitted one.
- [ ] **7.8.10** Mark **every** place the walk stopped with children left
      unvisited, the same way, regardless of which limit caused it — depth,
      node cap, or time budget are the same fact to whatever reads the
      payload, and each must be visible on the node it happened at (and
      propagated up to the root). A truncation mark that only appears for one
      of the three reasons is a silent gap for the other two.

**Bounds are in the native tree's own coordinate space, not a universal unit.**

- [ ] **7.8.11** Match whatever unit the **native** tree in the same bundle
      uses, so a viewer can overlay both trees on one frame: on Android
      that's display pixels, **including the root's on-screen display
      origin** (6.7); on iOS it's points, with no origin term needed on a
      full-screen window but a real one under split-screen / multi-window.
      Don't assume the two platforms share a unit just because your
      framework's own layout measurement happens to return
      density-independent numbers on both — one of those numbers is already
      in the native tree's unit, the other still needs converting.

**Never emit:** raw text content of any kind; a framework's free-text key
equivalent, if it has one; anything at all, beyond the fact that it exists,
from under a secure or hidden subtree.

---

## Part 8 — Report handlers

`onBeforeReportCreated` / `onAfterReportCreated` are how an embedder enriches a
report before it is sent: attachments, summary, description, labels, attributes.

### 8.1 `isTerminating` means process state, and only that

`true` → the process is in a terminal phase and will be killed when the method
returns; do the work **synchronously**. `false` → the platform is healthy.

It says nothing about **which thread you are on, or how long you have**. Those
are separate, they vary by path, and `false` does not by itself mean an
asynchronous round-trip will be waited for — see 8.1.3 and 8.3.5.

- [ ] **8.1.1** When `true`, do **not** round-trip to your managed runtime. The
      budget is ~3 s on a dying process and the runtime may already be gone.
- [ ] **8.1.2** Always call the completion callback. Where the pipeline waits on
      it, failing to call it stalls the report rather than merely skipping your
      contribution.
- [ ] **8.1.3** Do not read `false` as "I may take my time". iOS recovery and
      Android early-crash recovery report `false` — correctly, it is a fresh
      process — but run under a 3 s cap without waiting for the completion. On iOS a late completion still
      re-persists the report until the bundle is assembled; past that point, or if
      the process ends first, the work is gone. Treat the cap as the budget you
      actually have, and assume neither the main thread nor an unbounded deadline
      on any path.

**Per path:**

| | Android | iOS |
|---|---|---|
| Live report | `false`. Dedicated handler thread, **never** main. 30 s per handler, 60 s per chain | `false`. **Main** thread. 30 s per handler, 60 s per chain |
| Recovered on the next launch | `false`. When the SDK launches after your runtime exists (e.g. `launch` from JS), the recovered crash is dispatched on the **live** handler thread (`BugseeReportHandlerThread`) with the live budget; `onAfter` edits reach the crash bundle. NDK crashes included | `false` (`YES` before beta3, `bugsee-cocoa` #125). **Off** main, 3 s cap, completion not waited for |
| Early-crash recovery | `false`. Bounded path: `bugsee-report-handler-bounded` thread, 3 s cap, completion is a no-op and the SDK proceeds when the handler returns; may run **inline on main** inside `Application.onCreate` (`ReportHandler.java:63-70`) | as recovered |
| Dying process | `true` only for an uncaught Java exception: `onBefore` only, 3 s cap. `onAfter` runs on the next launch | Never `true` today: no producer |

**Trap: on iOS, a recovered report's `onAfter` edits are a coin flip today.**
The recovered report is persisted to the bundle as soon as the handler
**returns**, not when your completion callback runs — and the SDK does not
wait for your completion on this path either way (see above). Even a
synchronous edit races the SDK's own persist step, and in measurement it
landed in only about **one run in five**. This was confirmed as an iOS SDK
defect, with a fix pending at the time of writing. Until a fixed SDK ships,
treat every edit made from an iOS recovery handler as **best-effort**: don't
build a feature whose correctness depends on a recovered report reliably
carrying a wrapper edit on iOS, and don't add a test that asserts the edit
landed — it would be flaky by design, not by a bug in your bridge. Android's
recovered-report path is different: when the SDK launches after your runtime
already exists, it dispatches on the **live** handler thread and does wait
for you, so an edit made there reliably reaches the crash bundle (previous
row).

**Trap: Android skips handlers when its thread is gone.** If the handler thread
cannot start, or has been given up after host callbacks wedged it twice, the
callbacks for that report are **skipped** and the report ships without them
(`ReportHandler.java:76-92`). A handler that never returns costs every later
report in the process, not just its own.

iOS live handlers run on the main thread, so for a hang report they cannot run
while it is stuck (`bugsee-cocoa` #135, open).

### 8.2 Delivery is not once

- [ ] **8.2.1** `onBefore` is **at most once** and may be skipped entirely.
- [ ] **8.2.2** `onAfter` is **at least once** — make it idempotent. The exact
      guarantee still varies by path (`bugsee-cocoa` #115, `bugsee-android` #113).
- [ ] **8.2.3** Do not infer "this is a recovered crash" from `type` +
      `isTerminating`. `isTerminating` is now `false` on both platforms for a
      recovered report, so the pair cannot distinguish one — and `type == crash`
      has several producers anyway, including a live `logException`. There is no
      supported way to detect recovery from these two values; ask for the
      dedicated signal if you need one.

### 8.3 Bridging `Report` to a managed runtime

`Report` is a single object by design. Do not flatten it.

- [ ] **8.3.1** Expose a **proxy**: an opaque handle plus operations, mirroring
      the object.
- [ ] **8.3.2** Strings, labels, attributes and severity cross a bridge
      cleanly, apart from the value rules in 8.4.
- [ ] **8.3.3** Attachments and screenshots do **not**. Take a **file path** (or
      small bytes) from your runtime and do the work natively (8.4.6). Either is
      capped at 3 MB per attachment, and a report holds 5 attachments.
- [ ] **8.3.4** A report is live only until your completion runs. A late
      mutation is silently absent, which is indistinguishable from failure.
- [ ] **8.3.5** Your handler's deadline is the **SDK's**, not yours. If your
      runtime is slow, the SDK completes without you and a late enrichment races.
      Do not promise your users otherwise.

### 8.4 The report proxy: what the bridge must encode

The method-by-method contract is [`sdk/report-contract/`](../report-contract/).
These are the places where a bridge that forwards values unchanged is wrong, and
nothing tells you.

- [ ] **8.4.1** **Unset severity is iOS only.** An untouched iOS report reads `0`
      and ships `"severity": 0`; Android starts at `Medium` (2) and is never
      unset. Map an iOS `0` to your runtime's null/undefined, never to a level.
      On iOS crash and error reports currently ship `0` too, since no nextgen
      producer sets severity (report-contract open item 8).
- [ ] **8.4.2** **Out-of-range severity.** The iOS setter ignores anything
      outside 1–5, including `0`, keeps the current value and only logs. Validate
      in the wrapper and fail visibly there.
- [ ] **8.4.3** **Screenshot display ids** list the displays whose
      `getScreenshot` answers with an image, **ascending**. Setting a `null`
      screenshot removes the id. iOS empties the list after the bitmaps are
      released and on a recovered report. Both SDKs return the list sorted; Android
      builds before 7.3.0 did not.
- [ ] **8.4.4** **Completion thread of the async screenshot setter.** Android
      posts it to the calling thread's `Looper` (main if there is none), always
      after the call returns; iOS runs it synchronously on the calling thread
      before the call returns. Assume neither: hold no lock across the call that
      the completion needs, and do not assume the call has returned when it runs.
- [ ] **8.4.5** **Labels.** "Set" maps to Android `setLabels(List)` and iOS
      `replaceLabels:`, which is atomic; iOS has no `setLabels:`. Do not emulate
      it with clear-then-add.
- [ ] **8.4.6** **Attachments go by path or bytes.** Android
      `addAttachment(File, name, mimeType, move)` / `addAttachment(byte[], …)`;
      iOS `addAttachmentWithFilePath:name:mimeType:move:` /
      `addAttachmentWithData:name:mimeType:`. Each returns null when refused —
      report no longer live, file missing, attachment over 3 MB, 5-attachment cap —
      and your proxy must surface that null. Check the size before you cross the
      bridge when you can (a refused attachment is a `null`, not an exception).
      **Trap:** iOS `createAndAddAttachmentWithName:` (and Android
      `createAndAddAttachment` past the cap) can return an attachment that was
      never added. Use path/bytes. Content written through an attachment's
      `openStream()` is cut off **silently** past 3 MB (nothing to catch), which
      is one more reason to avoid streams.
- [ ] **8.4.7** **Forward only when the SDK will wait.** On Android a recovered
      crash on the live handler thread is worth forwarding: your edits land in
      the crash bundle. The bounded early-recovery path does not wait for your
      completion, so a round-trip to the managed runtime there is wasted.
      Complete it natively. The reference implementation tells the two apart by
      thread name (`BugseeReportHandlerThread` is live).
- [ ] **8.4.8** A cleared summary or description reaches `request.json` as `""`
      on iOS and `null` on Android. Clearing it needs a bridge that keeps nulls
      (1.5).

### 8.5 Enum values cross by value, never by ordinal

- [ ] **8.5.1** Map every enum by its **internal value**. Ordinals differ and
      shift between releases.
- [ ] **8.5.2** Extract enum values from SDK source and test them; do not hand-write.
      `IssueSeverity` is `VeryLow=1, Medium=2, High=3, Critical=4, Blocker=5` on
      Android and `Low=1` with the same 2–5 on iOS — the **names** diverge at 1.
- [ ] **8.5.3** Compare enums across **both** platforms. A fixture extracted from
      one SDK cannot see a divergence in the other.

---

## Part 9 — Options

- [ ] **9.1** Keys are `com.bugsee.option.*`. Use the registry in
      [`sdk/options/`](../options/), not string literals.
- [ ] **9.2** Endpoint: pass `com.bugsee.option.$$ENDPOINT`, without the API
      version, on both platforms. iOS's flat `endpoint` key still works as an alias.
- [ ] **9.3** `getLaunchOptions` returns defaults merged with overrides on both.
      For "what did the host set", Android also has `getHostLaunchOptions()`.
- [ ] **9.4** Hidden options (`$$ENDPOINT`, `$$WRAPPER`, `$$DEBUG`) must not
      appear in uploaded `sdk.options`. INFERRED: on iOS, hidden keys and
      `wrapper_info` may currently leak there — check a bundle before relying on it.
- [ ] **9.5** **iOS drops unknown option keys silently.** Gate every key by the
      platform's [manifest](../options/) and do not forward Android-only keys
      (`max-pending-*`) to iOS. iOS has published manifests for beta1 and beta2;
      Android generates one but does not publish it.

### 9.6 The option surface moves between releases — re-derive it, don't carry it forward

Options move between "iOS-only", "Android-only" and "shared" as the SDKs
converge, and a release can add keys with real defaults you need to know
exactly, not guess.

- [ ] **9.6.1** Re-derive your own classification of every option (shared vs.
      per-platform, and each one's type and default) from each SDK's source or
      published manifest **every time you bump a pinned version** — don't
      carry the previous release's table forward on the assumption that
      nothing moved.
- [ ] **9.6.2** Example, Android 7.3.0: a maximum-data-size option that had
      been iOS-only became **shared** — present and meaningful on both
      platforms, both in megabytes — but with **different defaults per
      platform** (iOS 50, Android 150); don't assume "shared" implies "same
      default". The same release added three Android-only keys in the same
      area: whether to treat a background low-memory kill as a detectable
      error, a cap on how many pending reports to retain, and a maximum age
      in days for a pending report before it's dropped.
- [ ] **9.6.3** Gate every key you forward by your own generated/verified list
      of what the **pinned version** actually accepts (9.5), not by what an
      older release accepted. An option an SDK has since dropped is silently
      ignored, not rejected — nothing will tell you it stopped working.

---

## Part 10 — Verifying on a device

Most of the wrong conclusions in the reference implementation came from runs that
**looked valid while measuring something incapable of producing the answer**. Four
separate times. Every one would have been caught by an assertion about the
*experiment* rather than the result.

### 10.1 Assert the experiment before trusting the result

- [ ] **10.1.1** **Assert which build you are testing.** Print the SDK banner and
      match its commit SHA against what you expect. A version *string* is not
      enough: a version **range** in a dependency graph silently outranks a local
      `-SNAPSHOT` of the same version, and both call themselves the same thing.
- [ ] **10.1.2** **Assert the SDK actually launched** before drawing any conclusion
      from its absence.
- [ ] **10.1.3** **Assert the precondition you staged actually took.** If you
      deleted a file to reach a branch, confirm it is gone.
- [ ] **10.1.4** **Assert the event you were testing for happened** — e.g. the
      process really died of `signal 11`.
- [ ] **10.1.5** Put these in the **harness**, not in the run you happen to be
      thinking about. A guard that is not the default is one you will forget
      exactly when you are moving fast.

### 10.2 Distinguish absence from proof

A negative result is only evidence if the setup could have produced a positive.
Absence of a handler call, of a device in a listing, of a compile error in one
configuration — none of these mean what they look like.

### 10.3 Useful device recipes

- [ ] **10.3.1** **Native crash:** `adb shell run-as <pkg> kill -11 $(adb shell pidof <pkg>)`.
      Plain `adb shell kill` is not permitted for app processes.
- [ ] **10.3.2** **Retain a report bundle** instead of letting it upload: enable
      **airplane mode** before the relaunch (`adb shell cmd connectivity airplane-mode enable`).
      Prefer this to pointing the endpoint at a dead port — a dead port changes
      upload *timing*, which perturbs unrelated code paths.
- [ ] **10.3.3** **Read a bundle:** pull it from
      `files/bugsee_data/bundles/*.bundle.zip` via `run-as` and read `request.json`.
- [ ] **10.3.4** **Crash across an app update:** install N, crash, install N+1
      **without** wiping data, relaunch. Assert a *different* build on each half.
- [ ] **10.3.5** **Deobfuscate a stack** against the mapping from the exact build
      that produced it (`library/build/outputs/mapping/release/mapping.txt`), not
      a rebuild.
- [ ] **10.3.6** **Trap: a simulator app built with code signing disabled is
      linker-signed, and the keychain then rejects the SDK's device-id write.**
      `errSecMissingEntitlement` (-34018) is logged from the native keychain
      helper. `launch()` can still resolve, and the SDK never reaches Launched.
      Erasing the simulator does not change the signature. Ad-hoc sign the
      simulator app (identity `-`, `flags=0x2`). A linker-signed slice
      (`flags=0x20002`) is what the keychain refuses. Do not drop the Launched
      assertion to hide it.

### 10.4 Reporting a finding to an SDK team

- [ ] **10.4.1** Separate what you measured from what you inferred.
- [ ] **10.4.2** Sample both arms equally before attributing a difference. One run
      per arm is not evidence.
- [ ] **10.4.3** State what you did **not** cover.
- [ ] **10.4.4** Withdraw promptly and in writing when the evidence does not hold.
      A team may already be acting on it.

### 10.5 A physical-device harness for a platform whose simulator can't prove everything

A simulator cannot produce a real crash reporter, real memory pressure, or a
real background-kill — some cases can only be verified on hardware. Building
that harness (illustrated below with iOS's `devicectl`; the same rules apply
to any on-device control tool) has its own traps.

- [ ] **10.5.1** Pin to an **allowlisted** device id, and verify device
      identity before every run, not once at setup. List the connected
      devices and check that the id, the model **and** the hardware
      identifier all agree with what you pinned; refuse outright anything
      that doesn't, including a device whose id merely shares a prefix with
      one you meant to refuse. **Fail closed:** an unset or unrecognised
      target must refuse to run, never fall back to "whichever device is
      attached" — a shared machine can have other people's devices paired to
      it, and silently running against one is a privacy incident waiting to
      happen.
- [ ] **10.5.2** A device-container **clear is a whole-container wipe, not a
      selective delete.** If your control tool's only removal primitive
      empties an entire app data container and keeps just the standard
      directories, don't assume you can clear one path within it. Assert
      afterwards that what you expect gone — the SDK's own data
      directories — is actually gone, rather than trusting the wipe command's
      exit code.
- [ ] **10.5.3** A debug build on a device with no local-network permission
      commonly can't reach your dev server at all, and instead runs its
      **built-in bundle** baked in at build time. Don't assume a managed-side
      change reaches the device until you've rebuilt, and give your harness a
      way to steer the app that doesn't depend on the dev server being
      reachable (a launch argument read at startup is one option) for exactly
      this reason.

### 10.6 Never let a test reach the real endpoint with a placeholder token

- [ ] **10.6.1** A placeholder/test token is not a safe default for an
      "online" test. Contacting the real endpoint with one only ever gets a
      rejection, for no benefit, from every machine that runs the suite.
      Route every test that doesn't specifically need the real server to a
      **dead** endpoint instead (a closed local port on the device or
      simulator itself is a good choice: it fails fast and never leaves the
      device).
- [ ] **10.6.2** **Trap: a rejected token can leave a persisted "stopped"
      flag that outlives the test that caused it.** At least one SDK stores a
      flag after a real-endpoint rejection and silently refuses to run on
      every later launch until that flag is cleared — regardless of what
      endpoint the later launch uses. One suite's accidental real-endpoint
      contact can then fail a completely unrelated suite, hours later, for a
      reason that has nothing to do with what it's testing. **Prevent the
      contact in the first place** (10.6.1); don't rely on being able to
      clear the flag afterwards — a full reinstall or container wipe may be
      the only reliable cure, and even that can fail if the platform caches
      the flag outside the wiped container.
- [ ] **10.6.3** **CI needs no real secret to run tests.** Put a placeholder
      token and a literal dead endpoint (a closed loopback port) in the
      workflow's own environment, and keep the real token out of every step but
      the one that proves the dashboard half (16.8). *Reference:*
      [#50](https://github.com/bugsee/bugsee-react-native/pull/50).
- [ ] **10.6.3a** **Guard the upload tool as well as the app.** Make the unit and
      mutation runs default to a dead loopback endpoint and a refusing proxy, and
      add a guard test that fails when anything spawns the upload CLI with a
      missing or non-loopback endpoint. A logging proxy is the check: the Phase
      13 review counted 88 attempts on the real API in one mutation run before
      the guard, and zero after. *Reference:* [#46](https://github.com/bugsee/bugsee-react-native/pull/46) (merged),
      `scripts/__tests__/no-real-endpoint.test.js`.
- [ ] **10.6.4** **Trap: a cold simulator times a launch out.** The iOS SDK
      compiles its Metal shaders from source on the **main thread** inside
      `launch()` (`startCapturing` → `InitMetalDevice` →
      `newLibraryWithSource:`, a synchronous XPC to `MTLCompilerService`). A job
      that erases the simulator before each run starts the compiler cold, main
      stays blocked, and both the status poll and the Launched completion wait
      on it. Observed: `Status.Launched` a median 2.1 s after the bundle ran, with
      a tail of 4, 7.3 and 7.9 s, and one failure in 46 runs on a 10 s budget.
      Add a **warm-up step**: run the installed app through its launch walk once
      against the dead endpoint, then stop it. Give the warm-up its own bundle
      server (a second Metro on its own port) and check that its launch arguments
      were taken, or it uses the configured endpoint. Do not lengthen the budget.
      Warmed, `Launched` came 0 to 233 ms after the bundle ran.
- [ ] **10.6.5** **SDK finding to raise with the iOS SDK team:** a real app
      with a cold Metal cache (first launch after install or an OS update) pays
      the same synchronous compile on main. Record it as a finding, not as a
      harness problem.

*Reference implementation:* [`bugsee-react-native#50`](https://github.com/bugsee/bugsee-react-native/pull/50) for 10.6.3 to
10.6.5; [#46](https://github.com/bugsee/bugsee-react-native/pull/46) for 10.6.3a.

### 10.7 Pixel assertions from the bundle's own media

When you need to prove something was actually rendered — a masked region, a
blackout, a specific frame's content — decode the bundle's real media files
rather than trusting a log line alone.

- [ ] **10.7.1** Probe the codec before assuming a container format. A
      bundle's video and image files may carry a non-standard extension in
      the manifest; that doesn't mean the bytes are non-standard. A capture
      video is typically a standard format (H.264 in an MP4 container) and a
      screenshot a standard image codec (for example WebP) regardless of what
      the file is named — both decode with stock tooling once you stop
      trusting the extension.
- [ ] **10.7.2** **Trap: decode with a frame-rate-passthrough option, or your
      frame count will lie.** A decoder that conforms its output to the
      container's *nominal* frame rate will duplicate or drop frames to match
      it, so the number of frames you read back can silently disagree with
      the number of frames the source actually has (observed on a real
      capture: 14 decoded frames against 6 real timestamps). If your test
      logic depends on a frame count matching a timestamp count, this
      mismatch corrupts it on nearly every real capture. Ask the decoder to
      pass frames through unmodified instead of conforming them (for
      `ffmpeg`, `-fps_mode passthrough`).

### 10.8 A filter scenario has to produce the event it filters

**Trap: a scenario that relies on traffic one platform's capture never sees.**
A network-filter end-to-end that waited for the SDK's own websocket and session
POST to appear passed on iOS, which captures them, and failed on Android with
`no-candidate`, because Android's OkHttp interceptor does not see Metro's
websocket or the SDK's own requests. The bundle held no network event to filter.
`network.test.ts` passed on the same device, so the capture itself worked.

- [ ] **10.8.1** Make the scenario issue its **own** request through a client
      the SDK instruments (5.3.4), to a dead endpoint, after launch. Do not borrow
      dev-server or SDK traffic.
- [ ] **10.8.2** Assert the preconditions the way 10.1 asks: that the event
      exists in the bundle before asserting what the filter did to it. Keep the
      assertions themselves unchanged.

*Reference implementation:* [`bugsee-react-native#53`](https://github.com/bugsee/bugsee-react-native/pull/53). A failure that
reproduces identically on `main` is not caused by your change ([#52](https://github.com/bugsee/bugsee-react-native/pull/52)
recorded exactly that), but record it and fix it.

- [ ] **10.8.3** **Trap: no URL in a scenario may contain `bugsee`, in any
      case, on iOS before 7.0.0-beta5.** A release build dropped every
      intercepted request whose URL contained lowercase `bugsee`
      (`BGSNetworkInterceptionIsBugseeURL`, a substring check, release only)
      while still recording the SDK's own traffic to a custom endpoint. A test
      fetch of `/bugsee-e2e-fetch/…` was missing from the bundle on iOS and
      present on Android, and it read as "the SDK does not capture the framework
      client". The framework client was captured. Beta5 (`bugsee-cocoa#192`, via
      #193) tells the SDK's own traffic apart by session instead, and the
      reference now asserts both that a customer request with `bugsee` in its
      path is recorded and that the SDK's own `/v2/sessions` traffic is not.
      Use **two helpers**, as the reference does. One builds the URL for every probe
      that is about something else and **throws on the word** in any case, so it
      cannot slip into a scenario unnoticed (this is the rule for a pre-beta5
      pin). The other builds the one dedicated URL with lowercase `bugsee` in
      both path and query, used only for the beta5 assertion. Without that
      second URL a regression in the filter is invisible again. *Reference:* [#55](https://github.com/bugsee/bugsee-react-native/pull/55), [#58](https://github.com/bugsee/bugsee-react-native/pull/58).

### 10.9 Mutation and other slow CI gates

A mutation gate that runs everything on every PR took about 72 minutes in the
reference (`src` about 44, then `scripts` about 28, in one job). Make it cheap
without making it optional.

**Landed** ([#49](https://github.com/bugsee/bugsee-react-native/pull/49), [#46](https://github.com/bugsee/bugsee-react-native/pull/46)):

- [ ] **10.9.1** One job per gate, in parallel, so the slowest gate sets the wall
      time. #49 did this for `src` and `scripts`; #46 added the build-plugin gate
      to the same matrix.
- [ ] **10.9.2** Skip static mutants only where measured. In the `scripts` gate
      they were 64% of the mutants and an estimated 99% of the time and dropping
      them cost nothing (a static mutant reruns the whole suite). In `src` they
      were mostly killed, and dropping them lowered the score from the gate's
      95 break to 92.26 without saving time. #49 set `ignoreStatic` on `scripts`
      only.
- [ ] **10.9.3** **Cap local concurrency** (`"concurrency": 3` in the configs)
      and run one gate at a time. An uncapped run took every core and one
      developer laptop ran out of RAM. CI passes its runner's core count
      (`--concurrency 4` on 4 vCPUs).
- [ ] **10.9.4** Keep the tests away from a real endpoint while they mutate
      (10.6.3a). Mutants multiply every accidental contact.

**Landed in [`bugsee-react-native#54`](https://github.com/bugsee/bugsee-react-native/pull/54) (merged):**

- [ ] **10.9.5** On a PR, run a gate only when the code it covers changes, and
      run every gate on `main`. The reference derives the filter from each gate's
      own config (its mutated files, its Jest `testMatch`, its Stryker config),
      and a **shared** file selects every gate: the manifest that holds the Jest
      config, the lockfile, the tsconfigs, the workflows, the sharding scripts. A
      test helper used by two gates must not skip one of them. An unselected gate
      shows as skipped, and a path filter is the only thing that skips one,
      never a score threshold.
- [ ] **10.9.6** **Shard a gate that is still too large** and merge the shards
      into **one score**. Stryker 10 has no sharding, so the reference cuts
      `mutate` ranges only between lines no mutant spans, balanced by mutant
      count. Shards run with `break` lifted and upload their reports. A `score`
      job merges them, checks that the merged mutant count equals the plan's, and
      enforces `break` on the merged score. A per-shard threshold hides a weak
      shard.
- [ ] **10.9.7** Give each gate its own cheap Jest config (only that gate's tests,
      `isolatedModules` and diagnostics off for mutation; typecheck stays in its
      own job), and check per-mutant statuses do not change. Measured in #54's
      sample: the dry run 19 s to 2 s.

---

## Part 11 — Managed exceptions

The native crash reporter does not see an exception that stays inside the
managed runtime. `logException` and `logUnhandledException` are how those
cross. A real native crash is a third path (10.3.1). A lifecycle event is
still not evidence that any of them produced a report (4.7).

- [ ] **11.1** Build the payload in the managed runtime and hand it across
      verbatim. The native side does not parse it, truncate it, or re-encode it.
- [ ] **11.2** Put the debug id of the loaded artifact on the report: a map of
      file to id, and the same id on each frame. That id is the id of the
      symbol file you upload (16.7). A frame without one cannot be symbolicated.
- [ ] **11.3** Install the runtime's global handlers, and a boundary for errors
      those handlers do not see. One incident is one report. A second handler
      that sees the same object files a second one.
- [ ] **11.4** Settle the completion exactly once, including when the SDK never
      calls it.

**Trap: iOS 7.0.0-beta3 compiles `logException` and `logUnhandledException` out
of the simulator**, and the no-op does not call completion. A simulator run
cannot prove exception capture, and a test that waits on the completion hangs.
Settle on a deadline.

**Trap: on a device, beta3 does not recover an unhandled exception.**
`logUnhandledException` stores `override_report.plcrash` and does not file a
live bundle. The next launch claims only `live_report.plcrash`. Measured on
`0d9c9d0a-9`: the completion fires, and the recovered list is empty.
`bugsee-cocoa` #177 claims the override file ahead of the live crash. It
shipped in **7.0.0-beta4**, and the reference asserts the recovery as a plain
test from then on ([#56](https://github.com/bugsee/bugsee-react-native/pull/56)). A pin older than beta4 can prove handled
`logException` only.

**Trap: crash recovery at the next launch was intermittent on iOS hardware in
beta3 and beta4.** In the reference's probe, 2 of 5 "JS fatal, terminate,
relaunch" cycles left `override_report.plcrash` unclaimed, with no report
dispatched and no bundle written, and beta4 lost 3 of 16
`SIGABRT` runs (the next launch claimed nothing and the handler was never
called) and 0 of 11 `SIGSEGV` runs (2026-10-06). All on the one allowlisted iPhone XS (`KRSFT` in the reference's test
comments and logs is that device, not a second one). A lead, not a proven cause: the preferences plist
holding the last-launch version keys was usually not on disk yet. **Beta5**
fixes it (`bugsee-cocoa#191`, via #194: recovery claims the previous run's
report by the build that armed the reporter), and the reference's recovery
cases are plain assertions on beta5 ([#58](https://github.com/bugsee/bugsee-react-native/pull/58)). Do not relaunch twice to
hide a miss on an older pin.

**Trap: Android 7.3.0 `logUnhandledException` files a crash report and an error
report** for one incident. The fix is commit `e1d56ed65` on
`fix/unhandled-error-single-report`, and it is not in 7.3.0. Leave both
reports in place until an SDK release contains that fix. Swallowing one of
them in the wrapper hides the incident the SDK meant to keep.

**Trap: do not plant the crash.** Copying `override_report.plcrash` onto
`live_report.plcrash`, or killing the process by a signal the reporter does
not own, produces a bundle your assertion will count and the SDK did not file.
That copy is how a beta3 recovery assertion goes green.

**`includeVideo` on an exception is a dead option in 7.x.** Android ignores it.
iOS records it and acts on nothing. Do not promise it.

---

## Part 12 — Reporting operations

`upload`, `showReportDialog` and `createReport` do different things.

- [ ] **12.1** `upload` files a report now, from a summary and a description.
- [ ] **12.2** `showReportDialog` is the UI. It does not file the report by itself.
- [ ] **12.3** `createReport` returns a live handle. Enrich it, then let it go.
      It is not `upload`.
- [ ] **12.4** Allow one created report at a time on iOS 7.0.0-beta3.
      `BugseeExtendedReport` keeps its attributes, and the
      screenshot-initialised flag, in file-scope globals. A second
      `createReport` resets the attributes of every earlier one.
- [ ] **12.5** iOS `upload` files `source.type = "unknown"`. Android files
      `code_upload`. Record each platform's value. Do not rewrite the iOS one.
- [ ] **12.6** `invalidate` clears what you hold, except a report whose upload
      or create is still in flight. Clearing that one drops the user's report.
      Everything else still clears.
- [ ] **12.7** `deleteCollectedDataOnDevice` runs on the main thread (2.5).
      While the SDK is launched it refuses: return false immediately, and do
      not wait out a deadline to do it. While it is stopped, including a nil
      shared instance, still call it. Expose both flags, `includingIntermediate`
      and `includingBundles` (default false), as in
      [On-device data deletion](../data-deletion/). The SDKs are required to
      run the completion exactly once, but until Android and iOS do in every
      case, the completion may never arrive: bound the wait and return false
      when the deadline fires. The reference wrapper uses the same 1.5 s cap as
      an unhandled-exception completion. The bound is only a hang guard: a wipe
      of a large backlog can outlast it, and a `false` from the deadline does
      not mean nothing was deleted. Drop the bound once the SDKs always fire.

---

## Part 13 — Notifications and spans

`notify` queues a persisted notification. It does not file a bug report. A
test that looks for a bundle afterwards is looking for a report the call does
not create.

A span is an object with a lifetime. The bridge is the strong reference that
would leak it.

- [ ] **13.1** Hold each native span until `finish`. `finish` drops the handle
      it was called with even when the SDK still reports the span unfinished,
      then drops every other retained span that now reports finished. A parent
      finish cancels its children, and those handles go too.
- [ ] **13.2** The first `finish` marks the handle dead and returns. A later
      call on that handle is an error. The first call is not.
- [ ] **13.3** A null span from the SDK is not retained.
- [ ] **13.4** After invalidate, the registry retains nothing and refuses later
      retains. Releasing the handles does not finish the spans.
- [ ] **13.5** Lock the registry against invalidate the same way you lock a
      created report (12.6).
- [ ] **13.6** If the host bridge queues a call that returns nothing and runs a
      call that returns a value immediately, the setters and `finish` have to
      be the same kind. Otherwise a setter and a finish change order. The
      reference wrapper returns a boolean from each setter so they run with
      `finish`.

---

## Part 14 — Appearance

One managed surface, two native shapes. Android is
`setColor(ReportAppearance constant, int)`. iOS is a writable `report*Color`
property on `BugseeTheme`.

- [ ] **14.1** Use the 7.x constants. Android's 6.x names
      (`ReportBackgroundColor`, with no `Report::` prefix) are a different
      generation, and 7.3.0 does not read them.
- [ ] **14.2** A string placeholder is not a color. It goes through the string
      setter.
- [ ] **14.3** A name that is on the cross-platform list but has no binding on
      this platform: a read returns empty and does not call native; a write
      throws. An unknown name throws on both. Decide that in the managed layer.
- [ ] **14.4** Define each name. A catch-all getter that validates on every
      access throws during the host language's own lookups, and enumerating
      the keys returns nothing.
- [ ] **14.5** Feedback colors are a different set. They ship with the feedback
      artefact (Part 15).

---

## Part 15 — Feedback is a separate artefact

`bugsee-android-feedback` is not pulled in by the core artefact (1.3). Android
reaches it through `Bugsee.ext(Feedback.class)`, not through methods on
`Bugsee`. iOS ships it as a separate package that pins the core exactly, so
the two pins move together. Declaring the artefact is the integration: the
reference wrapper registers nothing further for it. The UI, the greeting, the
listener and the feedback appearance live on this artefact.

---

## Part 16 — Symbols and the upload tool

Native crash capture and symbol upload are separate, and neither is useful
alone. Part 1.2 is the capture. This part is the readable stack.

- [ ] **16.1** Default both on. Add the wrapper's NDK dependency **and** write
      `plugin.ndk.enabled=true`. On plugin 4.x that flag is capture and upload
      together: it auto-adds the NDK artefact and registers symbol upload. It
      is not an upload-only switch. The wrapper's own dependency is a separate
      line (16.4).
- [ ] **16.2** An opt-out is for build time and upload size. When it is set, do
      not add the NDK dependency, remove a direct implementation line a
      previous run added, and remove `plugin.ndk.enabled` if this wrapper
      wrote it (or write `false`). A leftover `true` turns capture and upload
      back on: the plugin reads the flag and auto-adds the artefact. A line
      or a flag the app wrote itself stays. Remove only the symbol-level
      block you inserted.
- [ ] **16.3** An exclude drops transitive dependencies only. A direct
      implementation line you generated survives it. The opt-out deletes that
      line.
- [ ] **16.4** The wrapper's own dependency is how the app receives the NDK.
      The plugin may also write its own direct line. Those are different
      lines. The opt-out edits the app's build file.
- [ ] **16.5** Android mapping and NDK symbols are the Gradle plugin's job once
      it is applied. The properties file is at the **root** project, and the
      token key is the unprefixed `app_token=`. `plugin.appToken` is not read.
- [ ] **16.6** Some libraries ship pre-stripped. A symbol table does not
      recover them. Hermes and `libreactnative.so` are the observed Android
      case. Do not claim those frames symbolicated.
- [ ] **16.7** Inject the debug id into the artifact the program actually
      loads, after the bundler has composed it. An intermediate file that a
      later step replaces gives you a report whose id matches nothing you can
      upload, and a test that reads the intermediate file still passes. Keep
      the injected copy outside the directory the packager overwrites.
- [ ] **16.8** On a release build, every debug id the runtime put in the report
      equals the id on the file you would upload. That equality is the local
      half. A symbolicated frame on the dashboard is the other half, and the
      equality does not prove it.
- [ ] **16.9** The finish step returns the upload arguments. It does not run
      them. A unit test or a CI job that executes the upload needs a real app
      token, and a placeholder must not be sent (10.6). **Superseded for the
      source-map upload by 16.18**: the reference's `finish` now runs it. The
      token rule stands.
- [ ] **16.10** dSYMs go out from an Xcode scheme post-action. A build-phase
      script needs the user-script sandbox off, and Xcode 15+ defaults
      `ENABLE_USER_SCRIPT_SANDBOXING` to `YES`, which blocks it. Gate on
      Archive and Release. A debug build does not upload.
- [ ] **16.11** The CLI adds the API version path itself. Do not append `/v2`,
      and do not hardcode the host. An empty token variable stays unset. A
      present empty string is a token, and the request URL is then built with
      nothing in it.
- [ ] **16.12** The CLI daemonizes. Forcing it into the foreground makes the
      build wait on the upload. **For the source-map upload 16.18 makes that wait
      a conscious trade**: the reference waits, bounded by a 5-minute timeout, so
      a failure can warn. Do not copy the trade to the symbol upload.
- [ ] **16.13** The CLI is a dependency of the wrapper, not of the app. A
      package manager that does not hoist the wrapper's dependencies will not
      put it at the app root. Resolve it from the wrapper's own install.
- [ ] **16.14** Xcode's Archive `PATH` is `/usr/bin:/bin:/usr/sbin:/sbin`. A
      `node` on that path does not exist. Prefer the native binary for the
      machine's architecture, then an absolute path to node.
- [ ] **16.15** Gradle 9 removed `Project.exec`. A generated finish hook uses
      `ExecOperations`. Changing the launcher must not change what the command
      does. The inject step is the same command that now also uploads the source
      map (16.18), and 16.18 owns that; a launcher change must not start or stop
      the upload as a side effect.
      **Trap:** a generator that returns the file unchanged once its marker is
      present leaves the removed call in place on the next upgrade. When the
      marker is already there, rewrite that call inside the snippet you own.
      Do not replace every `exec` in the file. A second run, once the call is
      current, changes nothing.
- [ ] **16.16** iOS 7.0.0-beta3 cannot prove the id on the simulator (Part 11).
      A release build on a device, or on Android, can prove the equality in
      16.8. The dashboard half is a real upload to an existing application.
- [ ] **16.17** **Trap: the symbolicator reads `data.method`, and a frame whose
      name is in `data.member` is handed to it as `@line:column`.** The
      managed frame's function name is `data.member`. That is also the key
      the symbolicator writes back after a remap. The input formatter looks
      up `data.method` and, when `data` is present, does not fall through to
      the trace string. The missing name becomes `@1:493262`. The source-map
      matcher requires a non-empty name before `@`, so the frame comes back
      unchanged. A matching debug id, a `ready` symbol file, and a local
      lookup that resolves the column do not move the dashboard frame.
      Measured 2026-10-03 on a release Android report: frames carried
      `ca3c2293-943c-5364-a765-904571ccdf6c`, the uploaded map with that id
      was `ready`, column 493262 resolved locally to the throwing source
      line, and the dashboard frame stayed
      `index.android.bundle:1:493262`. Do not "fix" the wrapper by also
      sending `method`. The worker's formatter has to read `member`.
- [ ] **16.18** **The source-map chain.** The chain is: the bundler composes the
      final map, inject the debug id into the **composed** map (16.7), then
      `bugsee-cli debug-files upload --type sourcemaps` on that map. The
      reference's `finish` command does both after the last re-stamp, and
      `upload` can run alone. It uploads only with a real token and with
      source-map upload on. A placeholder or missing token logs one skip line. A
      failed or timed-out upload warns and never fails the build. The call is
      synchronous with a 5-minute timeout, which supersedes 16.9, 16.12 and
      16.15 for this upload. Skip, never re-stamp, when the bundler's
      `-output-source-map` is missing, so a stale map is never uploaded. An iOS
      Debug build skips the upload unless opted in, as Android never bundles
      debug variants. Before this chain, no build path uploaded a map and the
      plugin's `uploadSourcemaps` option did nothing. *Reference implementation:*
      [`bugsee-react-native#46`](https://github.com/bugsee/bugsee-react-native/pull/46) (merged 2026-10-06). The dashboard half
      still needs a real token and a crash run (16.8).
- [ ] **16.19** **Trap: one frame with no line and column emptied the whole
      symbolicated stack.** A native or bridge frame (a Hermes async-generator
      trampoline `next () ()`, any `.apply` or `.forEach` native frame) arrives
      with `line` and `column` null. The worker turned them into `@0:0`, the
      symbolicator's lookup raised on `-1`, and a single `try/except` around the
      loop returned `[]` for **every** frame. The results were applied only when
      the count equalled the frame count, so nothing was applied. Staging report
      `ART-107` (7 frames, one position-less) stayed minified with a ready map and
      a matching debug id. The only trace was one log line. The fix is in
      [`bugsee-background-worker#99`](https://github.com/bugsee/bugsee-background-worker/pull/99):
      a frame with line or column below 1 passes through untouched, each lookup
      has its own guard, and the result count equals the input count on every path.
      For a wrapper author: **send a frame without a position as it is, and never
      invent one.** Do not drop it, and do not substitute `0`. Test the
      symbolicator with a stack that contains one.
- [ ] **16.20** **Status: NDK `.so.sym` upload is not yet wired** in the
      reference wrapper (open). The Gradle plugin uploads mapping, NDK symbols
      and build info once applied (16.5), and 16.6 still applies to pre-stripped
      libraries. Do not claim native frames symbolicated until a device run
      shows it.

---

## Part 17 — Build-tool integrations that edit the customer's files

Part 16 depends on a build step that is not yours: a Gradle plugin applied, a
dependency added, a post-action written. A wrapper that automates that for the
customer edits files the customer owns. React Native does it with an Expo
config plugin. The same shape is a Flutter Gradle script, a Unity post-build
step, an MSBuild target, a Capacitor `cap sync` hook and a KMP Gradle plugin.
A text edit to a build file that is correct on the template and wrong on a real
project is a customer's broken build.

- [ ] **17.1** **Insert only at a canonical anchor line, and otherwise refuse.**
      The anchor is a whole line you recognise exactly (`dependencies {`, the
      `react {` opener, the root `buildscript {`). If the line is not exactly
      that, if its brace shares the line with other code, if the opener sits on
      the next line (Allman style), if the file holds the anchor twice or only
      nested, stop and report. Guessing is how a line lands mid-statement.
- [ ] **17.2** **Trap: an anchor line that ends inside an open block comment.**
      `dependencies { /*` looks canonical. Inserting after it puts your line
      inside the customer's comment, where it does nothing, and a naive
      idempotence check then re-inserts on every run so the file grows. Treat a
      line that ends inside a comment as **not canonical** wherever you insert
      *after* it. An insertion *before a closer* is safe, because a closer line
      never starts inside a comment. One lexer, shared by every transform, must
      know comments, strings and CRLF.
- [ ] **17.3** **Trap: a top-level-only block goes in once, at the top level.**
      Gradle's `plugins {}` must be top-level and there may be one. Prepending a
      second block, or inserting one inside `subprojects { buildscript {} }`
      because `buildscript` was found at any depth, produces a build Gradle
      rejects at configuration, with the user's own lines intact. Add to the
      existing top-level block before its closer, at the entries' indentation,
      and require depth zero for every anchor search.
- [ ] **17.4** **Recognise your own lines only by a marker, never by shape.**
      Your dependency line is exactly yours only with the marker and the
      version you wrote (`implementation "…:<v>" // bugsee:ndk`). A line the
      customer wrote that looks the same stays. So does a line that looks like
      yours inside a block comment. Remove a block you inserted only when it
      matches exactly, at one indentation, and refuse when the body changed. A
      stray marker may lose only its own matching comment lines.
- [ ] **17.5** **Never touch the customer's own equivalent dependency.** If the
      app already declares the artefact, do not add a second line and do not
      remove theirs on opt-out.
- [ ] **17.6** **Be idempotent and reversible.** A second run changes nothing, a
      `--no-clean`-style regeneration rewrites your pins in place, and the opt-out
      round trip returns the file **byte for byte**. When the marker is present,
      rewrite a stale call you own inside your own snippet (16.15) instead of
      returning the file unchanged.
- [ ] **17.7** **Never throw a raw error.** Refuse with a message that names the
      file, the anchor and what to add by hand. Do not echo a value from the file
      (1.6). A message that quotes a line holding only `{` and says it "shares its
      line" misleads, so say what is expected.
- [ ] **17.8** **Prove it with a corpus, not an example.** Collect real-world
      build files (current and old templates, CRLF, tabs, a BOM) and **hostile**
      ones (comments opened and closed on every anchor line, anchors in strings,
      Allman braces, duplicate and nested blocks, a customer's own copy of every
      line you add). For each, assert that every input line survives **byte for
      byte and in order**, the only extra lines are yours, and the file is either
      accepted or refused with a message. The reference's corpus reached 206 of 206 only
      after a rewrite, and each later review round's 50 to 80 new hostile
      inputs still found another way to change a customer's code. Review the corpus's
      oracle too: an exact ordered line-survival matcher, not "contains".
- [ ] **17.9** **Locale-insensitive keys.** Compare property keys and anchors
      with a locale-insensitive lower-casing. `tr_TR` turns `I` into a dotless
      `ı`; the reference runs a Gradle test under `tr_TR`.

*Reference implementation:* [`bugsee-react-native#46`](https://github.com/bugsee/bugsee-react-native/pull/46) (merged
2026-10-06), the Expo config plugin, under its own mutation gate (51 to 97, 10.9).

---

## Appendix A — Traps, ranked by cost

| Trap | Symptom | Part |
|---|---|---|
| NDK artefact not declared | No native crashes at all; build green | 1.2 |
| Gradle plugin 4.0.6 | Every extension silently unregistered | 1.4 |
| `mavenLocal()` left enabled after release-pinning | Unreproducible build on a machine with a stale local cache | 1.1 |
| Provider named `Bugsee*InitProvider` | Provider deleted from the APK | 2.2 |
| Wrapper registered from the managed runtime | Fails only on relaunch after a crash | 2.1 |
| Secure rectangles in the wrong unit | Redacts a third of the region on Android | 6.3 |
| Android origin refresh coupled only to a publish | Window moves, mask serves a stale origin | 6.7 |
| Secure rectangle re-measured only on layout | Leaks the region during a scroll | 6.6 |
| `requiresFiltering = false` on a network event | Android ships it unredacted | 5.3 |
| Superseded channel kept | Wrapper data silently dropped; Android never says | 5.1 |
| Filter awaited on the runtime thread | Runtime thread deadlocks | 5.4 |
| Lifecycle event read as proof of a report | Two wrong bug reports | 4.7 |
| Enum mapped by ordinal or by name | Silently valid, wrong value | 8.5 |
| iOS severity `0` mapped to a level | A severity nobody chose | 8.4 |
| Slow async `vh` reply | Tree missing; iOS budget drops to 50 ms | 7.7 |
| A single bad node throws inside the whole walk | Entire managed tree lost, every future capture | 7.8 |
| Fail-closed direction swapped between secure and hidden checks | One privacy rule silently disabled | 7.8 |
| CI guard only checks a symbol is mentioned | Wrong call path passes unnoticed | 7.8 |
| Wedged report handler on Android | Every later report ships without handlers | 8.1 |
| iOS recovered-report edit assumed reliable | Lands in only ~1 of 5 runs (SDK defect) | 8.1 |
| Host bridge drops nested nulls (RN iOS) | Clears and removals silently no-op, iOS only | 1.5 |
| Lone surrogate in JSON text | Whole event or patch rejected, iOS only | 1.5 |
| Attribute value trusted without read-back | A dropped value reports success | 3.5 |
| Error message echoes a rejected near-2^63 number | The message states a number nobody sent | 3.5 |
| iOS SDK call off the main thread | Launch logs and does not start; a green run can hide it | 2.5 |
| Every iOS call hopped, including channel submit and report completion | Filter deadlock, or an enrichment that misses its deadline | 2.5 |
| Framework HTTP assumed captured | Network tab empty, build green | 5.3 |
| iOS `createNetworkEvent` on beta3 | Factory returns nil; nothing is submitted | 5.3 |
| Android breadcrumb integers sent to iOS | A debug crumb is stored as an error | 5.3 |
| Console forwarded and also captured as the process log | Every debug line stored twice | 5.5 |
| Filter enabled before the listener is attached | iOS holds the gap request until process death | 5.5 |
| Log borrow equal to the SDK's 10 s recycle | A reply writes a pooled entry that now holds a different line | 5.5 |
| Log timer copied onto breadcrumbs or onto iOS | A late answer is dropped, or a nil decision discards a line the SDK would record | 5.5 |
| `logException` proved on the iOS simulator | The entry points are compiled out, and completion never runs | 11 |
| Unhandled exception proved by a recovered iOS bundle before beta4, or recovery assumed reliable before beta5 | The SDK stored the override file and did not claim it, or claimed it intermittently | 11 |
| Unhandled exception "fixed" by dropping one Android report | The report 7.3.0 meant to keep is gone | 11 |
| Second `createReport` on iOS beta3 | The first report's attributes disappear | 12 |
| `notify` asserted as a bug-report bundle | The test looks for a report that was never filed | 13 |
| Opt-out leaves `plugin.ndk.enabled=true` | The plugin re-adds the NDK and uploads symbols | 16 |
| Debug id injected into a map the bundler then replaces | Dashboard frame stays raw; a test of the intermediate file still passes | 16 |
| Frame name sent only as `data.member` | Debug id matches a ready map, and the dashboard frame stays on the bundle | 16.17 |
| Generated snippet treated as write-once | An upgrade leaves a removed API in the customer's build file | 16 |
| Version range beats local `-SNAPSHOT` | You test the wrong build | 10.1 |
| Real endpoint contacted with a placeholder token | A persisted "stopped" flag fails an unrelated suite later | 10.6 |
| Frame decoder without passthrough mode | Frame count silently disagrees with timestamp count | 10.7 |
| Device pin doesn't fail closed | Harness can run against the wrong physical device | 10.5 |
| Simulator app built with code signing disabled | Keychain returns -34018 and the SDK never reaches Launched | 10.3.6 |
| Raw native exception message or user value in a reject or a log | The value the filter was meant to remove reaches the report through the wrapper's own error path | 1.6 |
| Void bridge call queued behind a synchronous one | A filter is off for the line it protected, or a console line is filtered twice; one run in three | 5.6 |
| Synchronous `dispatch_sync` onto main from the bridge queue while the SDK needs that queue | Deadlock | 2.5.1 |
| Ordered setter wrapped as a promise, or left void, beside a returning call | `setName` then `finish` loses the name; `set` then `get` reads the old colour | 5.6.2a |
| Secure rectangle from a modal moved by the root's origin | The secure view is recorded in the clear | 6.8 |
| Unknown surface origin served as nothing | A new surface unredacted; fail closed instead | 6.8 |
| Second managed runtime in one process | The first runtime's surface lanes dropped | 6.8 |
| Placeholder token with a real endpoint in CI | Every machine that runs the suite is rejected | 10.6.3 |
| Upload CLI spawnable from a test or a mutant with a real endpoint | Dozens of real-API hits per mutation run | 10.6.3a |
| Cold simulator, iOS Metal shader compile on main in `launch()` | `Launched` never arrives inside the budget, one run in tens | 10.6 |
| Filter e2e that depends on traffic one platform never captures | `no-candidate` on Android, green on iOS | 10.8 |
| Mutation gate run in full on every PR, uncapped locally | 72-minute PRs; a laptop out of RAM | 10.9 |
| Path filter that omits a shared file | A gate is skipped for a change it covers | 10.9.5 |
| Customer URL containing `bugsee` on iOS before beta5 | A captured request is silently dropped (SDK-own-traffic rule) | 10.8.3 |
| One frame with no line or column in a source-mapped stack | The whole stack stays minified, with a ready map | 16.19 |
| Source map uploaded before the final re-stamp, or a stale one | A map whose id matches nothing | 16.18 |
| Build-file edit at a non-canonical anchor | Your line lands mid-statement or in a comment and grows each run | 17.1 |
| Anchor line ending inside an open block comment | Bugsee's line goes into the customer's comment | 17.2 |
| Second or nested `plugins {}` | Gradle rejects the build at configuration | 17.3 |
| Your own line recognised by shape | The customer's identical line is edited or deleted | 17.4 |

## Appendix B — Minimum viable wrapper

The smallest wrapper that is correct rather than merely working:

1. Versions pinned in one file, with a drift guard (1.1)
2. NDK artefact declared and verified on a device (1.2)
3. Gradle plugin ≥ 4.0.7 (1.4)
4. Registered before launch, provider correctly named (2.2)
5. Identity: type, version, context (Part 3)
6. Lifecycle events forwarded, unknown names included (Part 4)
7. If you forward host logs or network events: through the channel, latest
   channel stored, `requiresFiltering = true` (Part 5)
8. `requestData` answers — `null` is a valid answer (7.1)
9. Secure rectangles with the version contract and the right unit (Part 6)
10. Report handlers that always call completion and never block a dying process (8.1)

Parts 7.7, 8.3–8.4 and 9 can follow. Nothing above them can.

Parts 11–16 are the product surface after that minimum: exceptions, reports,
notifications, spans, appearance, feedback and symbols. They wait until the
list above is true.
