# Crash-signal mask: decision from the native SDK sources

Status: decided from source reading; **nothing here ran on a device or emulator** (see "NOT VERIFIED"). Sources read:
Android SDK `android/sdk` (branch `feat/memory-limiter-exit-report`, HEAD `27d4c6670`, version 7.5.0 line), iOS SDK `ios/sdk`
(+ vendored `BugseeDev/BugseeLib/plcrashreporter`, `ios/sdk/.docs/2026-10-14-hybrid-signal-handler*`), the sibling wrappers
(`cross/bugsee-unity`, the Flutter and React Native checkouts), and the earlier runtime research
(`research/crash-dotnet-repos.md` = [R], `research/crash-competitors.md` = [C]). Paths below are relative to the repo named.

## Decision

**Keep `CrashSignalMask.DefaultForDotNet`: ABRT | ILL | TRAP, plus FPE except on x86/x64. SEGV and BUS stay out of the default
on every platform and architecture. No code change.** The P7 gate semantics are unchanged: SEGV|BUS (and FPE on x86/x64) are
added only when the gate plan is Active and `DeviceVerified` is true; `DeviceVerified` stays false.

| Platform / arch | Default mask | Why |
|---|---|---|
| Android arm64, arm | ABRT, ILL, TRAP, FPE | no managed fault uses these; arm64 divide-by-zero never signals [R 6] |
| Android x86, x86_64 (emulator) | ABRT, ILL, TRAP | Mono and CoreCLR use SIGFPE for managed divide-by-zero here; the Android SDK's own doc says to leave FPE out on x86/x86_64 (`ndk/src/main/java/.../contracts/options/CrashSignals.java:15-18`) |
| iOS arm64 device | ABRT, ILL, TRAP, FPE | same as Android arm64; SEGV/BUS also drops the Mach EXC_BAD_ACCESS monitor (below) |
| iOS x64 simulator | ABRT, ILL, TRAP | idiv traps (SIGFPE / EXC_ARITHMETIC) |

Why not widen: the SDK has **no** mechanism that makes SEGV/BUS safe for a managed runtime (evidence 3 and 4). The SDK's own handler
reports first and chains afterwards, so a Mono/CoreCLR-handled NullReferenceException would be reported as a native crash. The
only safe widening is the P7 gate that sits in front of the SDK handler, which this repo owns and which is not device verified.

## Evidence

### 1. How the handlers install

**Android NDK (`android/sdk/ndk/jni/bugsee_crash_handler_crashpad.cc`)**
* Option `com.bugsee.option.capture.crash-signals`, int bit set: ABRT=1, SEGV=2, BUS=4, ILL=8, FPE=16, TRAP=32, ALL=63, DEFAULT=128
  (`CrashSignals.java:26-47`; native mirror `crashpad.cc:42-50`). `DEFAULT` alone resolves to ALL; a non-zero value with no valid bit
  also resolves to ALL; only an explicit 0 means "none of the selectable signals" (`CrashSignals.java:57-62`, `resolve`).
  SIGQUIT and SIGSYS have no bit and are always hooked (`crashpad.cc:57`, `:304-306`).
* Bit -> signal: `crash_signal_selected` (`:58-70`). A bit left out means the signal is **not hooked at all**, so the previously
  installed handler (Mono's) stays in place (option doc `NdkOptions.java:36-45`; commit 37ee8d771 "A signal left out keeps its
  previous handler, so a Mono runtime that turns SIGSEGV into NullReferenceException is no longer reported as a native crash",
  refs bugsee-unity#233).
* Two paths. In-process `sigaction` (`install_inproc_sigaction`, `:497-530`): flags `SA_SIGINFO|SA_RESTART|SA_ONSTACK`, one
  `sigaction` per selected signal, previous disposition saved in a seqlock-protected array (`:304-380`). Crashpad out-of-process
  (`prepare_crashpad_client`, `:556-567`): the unselected signals go to `SetUnhandledSignals`, which makes Crashpad skip them
  (`crashpad/util/posix/signals.cc:100-117`; the rollback code at `crashpad_client_linux.cc:228-265` also leaves them alone).
* **sigaltstack: the SDK never calls it** ("Do not call sigaltstack ourselves, never replace ART's", `:499-501`; no `sigaltstack`
  call in `ndk/jni/*.cc`). `SA_ONSTACK` just uses the thread's existing stack (ART, or CoreCLR's per-thread 16 KB stack [R 4]).
  Crashpad's `InitializeSignalStackForThread` exists in the vendored client (`crashpad_client_linux.cc:591-678`) but nothing in
  the Bugsee sources calls it.
* The mask is read once, at first arming (`bugsee_backend_set_crash_signals`, `:537-552`): a later launch in the same process with
  a different mask is ignored and logged.
* Ordering vs the runtime: the SDK arms from managed code or `Application.onCreate`, after `MonoRuntimeProvider` started Mono
  [R 3.2], so the SDK is **on top** of Mono. On Android every `sigaction` goes through libsigchain (ART special handlers, then the
  single user slot) [R 3.1].

**iOS (`ios/sdk/BugseeDev/BugseeLib`)**
* Same key and bits (`BugseeLib/BugseeConstants.h:57-81`), cast one to one onto `PLCrashReporterSignals`
  (`BGSCrashManager.m:162-170`, 208).
* Wrapper-aware default: `BGSResolveCrashSignals` (`Detection/Crash/BGSCrashSignals.h:26-35`) removes SEGV|BUS when the value is
  `Default` and the wrapper is Xamarin or **DOTNET**, keeps FPE (device argument), uses an explicit value as given. Header
  `BugseeOptions.h:185-188`: "SEGV and BUS are left out because the .NET runtime handles them itself". This is why the facade
  sends `wrapper_info.type = "DOTNET"`, and it also passes an explicit mask, which wins.
* Handler type default MachAndBSD: a Mach exception server plus BSD handlers. A bad memory access (EXC_BAD_ACCESS) is intercepted
  if SEGV **or** BUS is selected (`.docs/2026-10-14-hybrid-signal-handler.md` section 2, `monitoredSignals` row), so leaving both
  out also removes the Mach monitor that would otherwise see every managed NRE before Mono/NativeAOT's no-op task port [R 7].
* BSD install: `PLCrashSignalHandler.mm:440` `SA_SIGINFO|SA_ONSTACK`, previous action saved (`:128-136`, `:440-455`). **sigaltstack:
  yes**, once per process, a 64 KB heap stack on the launching thread (`:361-363`, `:404`, not on tvOS). That replaces whatever
  alternate stack that thread had (residual risk R4).

### 2. What the sibling wrappers pass

| Wrapper | Passes | Why (code / commit) |
|---|---|---|
| Unity (`cross/bugsee-unity`) | nothing: SDK default (every signal). Typed `CrashSignals`, `Documentation~/index.md:59,76-78`, `CHANGELOG.md:60-62` | IL2CPP raises NullReferenceException from explicit generated null checks, not a signal, so it is safe; excluding SEGV/BUS "would hide real crashes" (device-checked on iPhone XS and an HONOR phone). Unity **Mono** Android: no phantom report seen on one device (SDK 7.4.2, ARMv7), but "not established whether Mono raised these through its SIGSEGV handler or explicit checks"; `DetectAndReportCrashNdk=false` is the documented escape hatch |
| Flutter (`bugsee-flutter` `lib/src/options/bugsee_options.g.dart:434-451`) | nothing (generated option, no default) | Dart AOT uses explicit null checks, no signals for control flow [iOS research 5]. Doc says leave SEGV/BUS out for Mono hosts, `63 & ~(2|4)` = 57 |
| React Native (`bugsee-react-native` `docs/launch-options.md:73`, `docs/release-notes.md:46`) | nothing (unset = 128) | Hermes uses SIGPROF only; JSC faults are Mach thread-level [iOS research 6]. Same "leave SEGV and BUS out when the app hosts a Mono runtime" doc line |
| Unreal (`cross/bugsee-unreal`) | not available | the checkout is an empty directory; no code or docs to read |

Only .NET (a Mono/CoreCLR host) is in the hazard class; the siblings pass nothing because their runtimes do not use SEGV/BUS.
The Unity Mono observation is the one result against the hazard. It is unexplained (Unity's Mono fork on ARMv7 is not net8 Mono),
and the net8 evidence the other way is a reported case: dotnet/android#9055 (Sentry: SIGSEGV for a caught NRE, MAUI Release)
[R 3.3]. It does not transfer to .NET and is not relied on.

### 3. Chaining, and can the SDK tell a runtime-handled SEGV?

* **Both SDKs capture first, chain second.**
  * Android in-proc: `inproc_sigaction` (`crashpad.cc:471-495`) calls `bugsee_crash_try_begin` + `bugsee_on_crash_captured`
    (`:485-487`, which writes the crash marker) and only then `restore_and_reraise` (`:431-469`): it reinstalls the saved previous
    action with `sigaction(signo, &prev)` and re-sends the signal with the original siginfo (`rt_tgsigqueueinfo`). The previous
    handler (Mono) then turns the fault into a managed exception, but the report is already written, the one-shot latch is spent,
    and the SDK's handler for that signal is **uninstalled** (so a later real native crash on that signal is lost).
  * Android Crashpad: the last-chance handler (`:249-301`) writes the marker and returns false; Crashpad then restores the old
    action and re-raises (`signals.cc:301-352`, `RestoreHandlerAndReraiseSignalOnReturn`). Same order.
  * iOS: PLCR's BSD callbacks write the report, then `previous_action_callback` forwards to the previous handler
    (`PLCrashSignalHandler.mm:112`, `:214-232`; hybrid doc section 2 and `research-runtime-signals.md` "PLCrashReporter behavior").
    The Mach callback writes the report and returns KERN_FAILURE so the kernel still raises the BSD signal.
* **No detection of "the runtime handled it".** Nothing in `ndk/jni/*.cc` or the iOS crash manager compares PC/SP after the
  previous handler returns, inspects the faulting module, or knows about Mono/CoreCLR (grep of `mono|unity|managed|xamarin|il2cpp`
  in `ndk/jni` hits only documentation comments). The only filter is `bugsee_is_ignored_software_signal`
  (`bugsee_sig_ign_policy.h`), which is about SIG_IGN, not about runtimes. The "recovered by Mono" check exists only in this
  repo's P7 gate (Sentry-style PC/SP compare).
* Runtime signals (all from [R], net8 Mono, CoreCLR .NET 10+, NativeAOT):
  * Mono: handles SIGSEGV, SIGBUS (`mono_sigsegv_signal_handler`, `mini-runtime.c:3802-3935`), SIGFPE, SIGABRT, chains for faults
    outside managed code; SIGILL/SIGSYS only crash-dump; no SIGTRAP. Managed NRE = SIGSEGV (and SIGBUS on some Apple paths).
    Android net8: `mono_set_signal_chaining(1)` (`monodroid-glue.cc:796-797`).
  * CoreCLR: SIGSEGV, SIGBUS, SIGFPE, SIGILL, SIGTRAP, SIGABRT on BSD signals (`pal/src/exception/signal.cpp`); iOS likely Mach ports
    (`HAVE_MACH_EXCEPTIONS`, UNVERIFIED for iOS). NativeAOT: SIGSEGV and SIGFPE only (`HardwareExceptions.cpp`).
  * Managed divide-by-zero signals only on x86/x64 [R 6].
  * SIGABRT carries unhandled managed exceptions and runtime asserts: keep it. SIGILL is never a managed-exception signal on Mono.
    SIGTRAP is consumed by CoreCLR only for debugger breakpoints.

### 4. Does the SDK make SEGV/BUS safe for a managed runtime?

**No.** Only exclusion (the bit mask above) and, on iOS, the wrapper-type default that is the same exclusion. No chain-first mode,
no preload/"install early, no-op until init" mode (Sentry's approach on CoreCLR/iOS [C 3.2, 3.4]), no managed-PC filter. So SEGV/BUS
under the SDK's own handler is **not** safe, and the claim "the SDK sources prove SEGV/BUS safe" is false. No change is proposed to
widen the default.

## Recommendation beyond the default (not code, not done here)

1. Ask the SDK teams for a real mechanism: a chain-first mode (call previous handler, report only if PC/SP unchanged or it never
   returned) or an early-install, init-later mode. The Android `CrashSignals` doc already names the Mono problem, so the need is
   recognised; the mask is the only tool shipped.
2. Until then, the P7 gate remains the only route to reporting native SEGV/BUS in a .NET app; it needs the device matrix
   (`p7-crashgate.md` section 9) before `DeviceVerified` flips.
3. A known loss, document to embedders: with the default, a genuine native null dereference, JNI/P-Invoke fault or Mono/GC
   SEGV is not reported by the SDK (the common MAUI SIGSEGVs [R 3.6]); an embedder who wants it passes an explicit mask and
   accepts duplicate reports for caught NREs on Mono.

## Residual risks

* R1. **Genuine native SEGV/BUS lost** under the default (above). Unchanged by this decision.
* R2. **Install order.** Because the SDK is installed after the runtime, even the *excluded* design relies on the runtime keeping its
  handlers for SEGV/BUS: if anything later takes them over, nothing is reported. Not observed.
* R3. **Android: first arming wins** (`:537-552`): a relaunch in the same process with another mask is ignored, so the default
  cannot be corrected at runtime.
* R4. **iOS sigaltstack replacement.** PLCR registers its own 64 KB alternate stack on the launching thread (`:404`), replacing any
  existing one. CoreCLR allocates a 16 KB stack per managed thread and frees it assuming it is still installed ([R 4],
  dotnet/runtime#136853 closed, #138394 open). Launching from a managed thread on CoreCLR may leak or mix stacks. Android is
  not affected (the SDK never calls sigaltstack).
* R5. **SIGABRT duplicates.** A fatal managed exception ends as abort() and is reported as a native crash as well as a managed
  one (Android Mono `abort_application`, iOS `xamarin_unhandled_exception_handler`); CoreCLR iOS may not deliver it to a
  later-installed handler at all (dotnet/runtime#137726). Handled in the exception/report layer (P5), not in the mask.
* R6. **SIGTRAP under CoreCLR with a debugger attached**, and ILL/TRAP from debugger use, can be reported as crashes. Not
  filtered by the SDK.
* R7. **Mono net8 resets SIGABRT/SIGILL to SIG_DFL** after its own first native crash dump only if the reporter was installed
  *before* Mono (dotnet/runtime#125835, not in release/8.0). Not our order; irrelevant unless an embedder preloads.
* R8. **FPE on x86/x64 simulator/emulator**: excluded by us; the iOS SDK's own DOTNET default keeps it. Stricter than the SDK, so
  safe, but a native SIGFPE there is not reported.
* R9. **Mono-on-Android mask wins once**: on Android the key reaches the SDK only when the NDK module is present
  (`AndroidNdkPresent`); without it the mask is dropped and the SDK's own default (ALL) does not apply either, because the
  handler does not exist.

## NOT VERIFIED (no device or emulator run)

* That the default mask produces no phantom crash for a caught NRE on net8 Mono Android (arm64, x86_64), CoreCLR Android, Mono
  and CoreCLR/NativeAOT iOS. Source reading only.
* That excluding SEGV|BUS really removes the iOS Mach EXC_BAD_ACCESS monitor in the shipped xcframework (read from the fork
  design doc and the earlier research, not re-built or run).
* That Unity's Mono result (no phantom crash on ARMv7) has any bearing on net8 Mono.
* iOS CoreCLR `HAVE_MACH_EXCEPTIONS`, NativeAOT hijack signal on iOS, Android Mono x86_64 `ENABLE_SIGALTSTACK` ([R 12]).
* Whether the shipped Android SDK 7.6.1 / iOS 7.1.0 binaries match the source revisions read here (the Android tree read is at the
  7.5.0 line plus later commits; the iOS tree is the working checkout).
* The P7 gate on any device (`CrashGateEvidence.DeviceVerified` is false and stays false).
