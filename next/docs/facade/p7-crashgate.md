# P7: the native crash gate

Owner: P7. Scope: stop a managed `NullReferenceException` / `DivideByZeroException` (the runtime's own handling of a
SIGSEGV / SIGBUS / SIGFPE) from being reported as a **native crash** while real native crashes are still reported,
**without changing the native Bugsee SDKs**. Evidence: `research/crash-competitors.md` and `research/crash-dotnet-repos.md`
(read in full; every claim below cites them as [C] and [R] with their own V/I/U marks). Nothing here has run on a device or an
emulator: see "Verification status" for exactly what ran where.

## 1. The problem in one paragraph

Mono and CoreCLR generate code that faults on a null dereference and rely on their own signal handler to turn the fault into a
managed exception [R 1, 2]. The Bugsee native SDK installs its handler when it launches, which is after the runtime started,
so it is **on top**: it sees the fault first, reports a "native crash" and then chains to the runtime, which turns it into a
managed exception the app handles. One caught NRE becomes one false crash report. The SDK's mask for the .NET wrapper
therefore leaves SEGV and BUS out today (`CrashSignalMask.DefaultForDotNet`), which also loses every genuine native
SEGV/BUS (JNI, P/Invoke, GC or runtime bugs; [R 10.2.5]).

**Evidence from the native SDK sources (`crash-mask-decision.md`).** Both SDKs capture first and chain to the previous handler
afterwards (Android `bugsee_crash_handler_crashpad.cc:471-495` then `restore_and_reraise`; Crashpad `signals.cc:301-352`; iOS
`PLCrashSignalHandler.mm:112,214-232`), neither compares PC/SP or knows about Mono/CoreCLR, and the only runtime-aware tool is the
mask itself (Android `NdkOptions.CrashSignals`, iOS `BGSResolveCrashSignals` for type DOTNET). So SEGV/BUS under the SDK's own
handler is not safe, and this gate is the only route to reporting them. The default mask is therefore decided (it is no longer
"pending SDK-team confirmation"), still from source reading only; nothing was verified on a device.

## 2. What the evidence says, and the decision

| Option | Who | Verdict for Bugsee |
|---|---|---|
| Do nothing and document | Bugsnag, Firebase, Embrace [C 2] | Rejected: false crashes. |
| Drop SEGV from the mask / suppress in a filter | Raygun `hijackSignals`, Sentry `SuppressSegfaults` [C 3.3] | Rejected as the answer; it is our **current default** and the gap this module closes. Hides real native SEGV. |
| Install before the runtime (preload) | Sentry on CoreCLR and iOS [C 3.2, 3.4] | Needs the native SDK to expose "install early, no-op until init". We may not change the SDKs. Rejected for now (`Preload` maps to Off, section 5). |
| Remove and reinstall runtime handlers | App Center, Mono < 4.8 [C 7] | The API is gone in .NET 6+ [R 3.3]. |
| **Gate on top of the SDK: forward to the runtime first, recovery check, then the SDK** | Datadog (predicate) + Sentry `CHAIN_AT_START` (recovery check, raw mask) [C 3.2, 4] | **Chosen.** Needs no SDK change: the gate is one more handler installed after the SDK launched. |

The gate takes Datadog's *predicate* (forward first only when the fault could be a managed null reference or division, so
every other fault, and every SIGABRT, goes straight to the SDK exactly as today) and Sentry's *recovery check* (compare PC and
SP before and after the runtime handler; a change means the runtime converted the fault) [C 3.2, 4]. Datadog's `dlsym` on
`mono_jit_info_table_find` is not used: it needs Mono symbols exported from the handler's library [C 4 caveats, U] and does not
exist on CoreCLR. Our predicate is cheaper and runtime independent (below); a false positive of the predicate only costs one
extra call into the runtime, never a wrong report, because the recovery check still decides.

## 3. Can the bindings carry native code? Android: yes, but we do not use JNI

Checked in this worktree:

* The NDK is installed on the build machine (`~/Library/Android/sdk/ndk/{26.1,27.0,27.1,28.2}`); `clang` targets all four
  Android ABIs, so native code in the bindings is possible.
* `Bugsee.Android.Bindings.csproj` builds its Java glue with `javac` into an AAR (`_BugseeBuildWrapperAar`) and has **no** native
  step. P1 owns that file and it is not edited here (request 1 in `p7-crashgate-requests.md`).

Decision, the smallest design that works: **a plain C shared library `libbugseecrashgate.so` with a C ABI (no JNI, no Java)**,
called from managed code by P/Invoke (`Internal/Crash/CrashGateInterop.cs`). Reasons: the library needs nothing from the JVM
(it calls `sigaction`), so there is no Java class to bind, no `Metadata.xml` change and no ProGuard rule; the same C file builds
on a Mac host for the child-process harness; managed code decides everything else. The library is shipped per ABI as
`AndroidNativeLibrary` items (request 1). **If the library is absent** (not packaged, wrong ABI) the P/Invoke throws
`DllNotFoundException`, the controller catches it and the gate is simply not installed: behaviour is exactly the old one
(SEGV/BUS stay out of the mask because `CrashGateHook.Resolve` takes the snapshot before the mask is final and widens it only
when the snapshot covers the gated signals; a missing library makes the snapshot throw, so the mask stays ABRT|ILL|TRAP, section 7).
The managed/Java-visible fallback, with no native code at all, is the mask the SDK already honours
(`capture.crash-signals`); that is the status quo and is the documented fallback when the gate is Off.

iOS: the iOS native half is deferred. The C core is portable (the SIGFPE codes use the platform's `FPE_INTDIV`/`FPE_INTOVF`,
which are 1 and 2 on Linux/Android and 7 and 8 on Darwin), but nothing wraps or builds it for iOS: there is no Objective-C glue,
no build script and no test for it in this tree. `CrashGateInterop` used to bind `bgcg_*` to `__Internal` on iOS with no native code behind it yet. Such a P/Invoke is resolved at link time (direct P/Invoke from
AOT), and `Bugsee.dll` is not trimmed under the default trim mode, so binding `bgcg_*` there would plausibly fail an app's
native link with undefined symbols, even though the planner keeps Apple Off (section 8) and the call is never reached at runtime.
Therefore `CrashGateInterop` declares no P/Invoke at all under `#if IOS`: its three methods throw `DllNotFoundException`, which
the controller reports as `NativeUnavailable`. A guard test fails if a `__Internal` import returns while there is no iOS native
half. No app link was run to confirm the original link failure; the fix removes the symbols instead. Deferred reason: Apple needs
the exception-port design of section 8 and device evidence first.

## 3a. Algorithm (native core, `bgcg_core.c`)

Two entry points that managed code calls around SDK launch:

1. `bgcg_snapshot()` **before** the native SDK launches: records the current `sigaction` of SIGSEGV, SIGBUS, SIGFPE. At that
   point the handler is the runtime's (Mono or CoreCLR registered at process start; on Android behind ART's libsigchain, which
   is why we only ever use `sigaction`, never raw `rt_sigaction`). Returns the mask of signals that have a real handler
   (`SIG_DFL`/`SIG_IGN` leave nothing to forward to, so those signals are not gated).
2. `bgcg_install(signals, blockMode, nullAreaLimit)` **after** launch: records the current action as the SDK's, installs the
   gate handler for each requested signal whose current action differs from the snapshot (equal means the SDK did not take the
   signal, so there is nothing to gate). Flags `SA_SIGINFO | SA_ONSTACK`; **no `sigaltstack` call at all** (we respect the
   thread's existing alternate stack and never allocate or free one; [C 3.1, 9.5]).

The gate handler `gate(sig, info, ucontext)`:

```
if !may_recover(sig, info, ip): call SDK handler; return            # SIGABRT is never gated: not in the mask
record ip0, sp0
if blockMode == RawSyscall: block sig with raw rt_sigprocmask       # Android only
call runtime handler(sig, info, ucontext)                            # may return (Mono) or not (CoreCLR) 
if ip != ip0 or sp != sp0: [restore mask] return                    # runtime converted it to a managed exception
else (not recovered): if RawSyscall: reinstall gate, consume the pending signal with rt_sigtimedwait, restore mask
call SDK handler (it reports, then chains to the runtime again as it always did); a second entry restores SIG_DFL and returns
```

Why each element (all from the evidence):

* **Predicate** `may_recover`: SIGSEGV/SIGBUS only when the fault address is inside the null area (`< nullAreaLimit`, default
  64 KiB: Mono's implicit null check is the first page, CoreCLR and NativeAOT may use more) and not equal to the PC (a jump to
  address 0 is not a null read) [C 4 step 2, R 2.1, 5]; SIGFPE only on x86/x64 and only for `FPE_INTDIV`/`FPE_INTOVF`, because
  arm64 divides by zero without a signal and the JIT emits an explicit check [R 6]. Everything else, including a raised
  SIGFPE (`SI_USER`), goes to the SDK unchanged.
* **Never chain SIGABRT first** (Sentry [C 3.2]): chaining to `SIG_DFL` re-raises and loops, and SIGABRT carries unhandled
  managed exceptions and runtime asserts [R 3.5]. The C core rejects any bit other than SEGV/BUS/FPE.
* **Raw `rt_sigprocmask` on Android** (API >= 26): libsigchain silently drops `sigprocmask` requests made outside its own
  handlers [C 3.1, R 3.1]; Sentry uses the raw syscall for exactly this. The block makes debuggerd's re-send of the signal
  (which Mono's chaining triggers on a non-recoverable fault) stay pending instead of killing the process before we report.
* **API < 26: no gate** (old debuggerd SIGKILLs the process after the chained handler runs) [C 3.2]; the plan is Off and the
  order is the old default.
* **Recovery check by PC/SP** [C 3.2, 4]; the runtime handler may not return at all (CoreCLR restores the context itself), which
  is equivalent to the old flow because we call it with the same arguments the kernel would have.
* **Loop guard**: after the gate handed a fault to the SDK once, a second entry for the same signal restores `SIG_DFL` and
  returns (the fault re-executes into the default action) instead of cycling.
* **Not gated** and why: see the strategy table.

## 4. Runtime detection (managed, `CrashRuntimeDetector`)

Mono: `Type.GetType("Mono.RuntimeStructs") != null` (the probe Sentry uses [C 3.3]). CoreCLR and NativeAOT: not Mono and
`RuntimeFeature.IsDynamicCodeSupported` (CoreCLR true, NativeAOT false); anything uncertain is `Unknown`, which is Off. The version
used for the Mono version gate is `Environment.Version` (the runtime version, 8.0.x / 9.0.x / 10.0.x).

## 5. Strategy selection (pure code: `CrashGatePlanner`)

Input is the `CrashHandlerStrategy` value P2 stores (`Default=0, ChainAtStart=1, Preload=2, Auto=3`, the names Sentry uses;
P2's enum `BugseeCrashHandlerStrategy`, inert today) plus platform, runtime, runtime version, API level, architecture, the
SDK's mask. First matching row wins:

| # | Condition | Plan | Reason | Evidence |
|---|---|---|---|---|
| 1 | strategy `Default` | Off | `StrategyDefault` | today's order; the inert default of P2 |
| 2 | strategy `Preload` | Off | `PreloadUnsupported` | needs the native SDK to install before the runtime [C 10.1]; we may not change it |
| 3 | platform neither Android nor Apple | Off | `UnsupportedPlatform` | |
| 4 | runtime `Unknown` | Off | `UnknownRuntime` | never guess |
| 5 | runtime CoreCLR or NativeAOT | Off | `RuntimeNotSupported` | Sentry never applies chain-at-start to CoreCLR (it preloads) [C 3.3, 10.3]; NativeAOT does not install SIGBUS [R 5]; unverified |
| 6 | Mono and runtime version in 10.0.0 to 10.0.3 | Off | `RuntimeVersionBroken` | `dotnet/runtime#123346`: async stack walk assertion when Mono handles a native crash [C 3.3, R 2.6] |
| 7 | Android and API level < 26 | Off | `ApiLevelTooLow` | debuggerd SIGKILL [C 3.2] |
| 8 | Apple and not `AppleGateEnabled` (evidence constant, false) | Off | `AppleUnverified` | section 8 |
| 9 | SDK mask has none of SEGV, BUS, FPE | Off | `NoGatedSignals` | nothing to gate |
| 10 | otherwise (`ChainAtStart` or `Auto`) | **Active**: gated = (SDK mask AND {SEGV, BUS, FPE}), FPE dropped off x86/x64; block mode `RawSyscall` on Android, `None` on Apple | `Active` | |

`ChainAtStart` and `Auto` currently behave the same (Auto reserved for "pick the best as evidence grows").

## 6. The hook P2 consumes (exact names; no P2 file is edited)

All in `namespace BugseePlugin.Internal.Crash`, under `src/Bugsee/Internal/Crash/`:

```csharp
// 1. When P2 assembles the launch options (before the native launch):
CrashGateResolution resolution = CrashGateHook.Resolve(
    int requestedStrategy,          // (int)options.CrashHandlerStrategy: Default=0 ChainAtStart=1 Preload=2 Auto=3
    CrashGatePlatform platform,     // Android | Apple
    int apiLevel,                   // Android SdkInt, 0 on Apple
    CrashSignals? explicitMask);    // the embedder's mask, or null = use the policy default
// resolution.EffectiveMask -> pass as capture.crash-signals (policy default unless explicitMask was given)
// resolution.Plan          -> Active, Reason, GatedSignals, BlockMode (all documented in section 5)

// resolution.Controller    -> already holds the snapshot (bgcg_snapshot ran inside Resolve, before the mask was final)

// 2. Immediately AFTER the native launch call returned:
resolution.Controller!.AfterLaunch();   // a CrashGateController; bgcg_install; never throws; controller.Installed tells the result
```

`CrashGateHook.Resolve` reads the runtime, version and architecture itself (`CrashRuntimeDetector`, `Environment.Version`,
`RuntimeInformation.ProcessArchitecture`); the overload taking explicit values is what the tests use. `BeforeLaunch` stays idempotent (the snapshot is taken once), so a launch path that still calls it is harmless. A controller whose
snapshot was not taken installs nothing. Both calls are synchronous and inline (design rule S3: nothing is posted).
P2's launch path now makes both calls (`LaunchOptionsTranslator` and `LifecycleController`, see `p7-crashgate-requests.md`); the gate itself stays inert until `DeviceVerified` is flipped and the native library is packaged.

## 7. Recommended `CrashSignalMask` default as a function of strategy (pure code: `CrashGateMaskPolicy`)

`CrashSignalMask.DefaultForDotNet(arch)` (P2 file, unchanged) is the **gate-off** default: SIGABRT | SIGILL | SIGTRAP, plus
SIGFPE on arm (P2's pinned decision: arm64 division by zero never signals, [R 6]). The policy adds to it only when the plan is
Active **and** the gate is device verified:

| Plan | Device-verified gate | x86 / x64 | arm / arm64 |
|---|---|---|---|
| not Active (any reason) | any | ABRT\|ILL\|TRAP | ABRT\|ILL\|TRAP\|FPE |
| Active | no (`CrashGateEvidence.DeviceVerified` is `false`) | ABRT\|ILL\|TRAP | ABRT\|ILL\|TRAP\|FPE |
| Active | yes | ABRT\|ILL\|TRAP\|SEGV\|BUS\|FPE | ABRT\|ILL\|TRAP\|SEGV\|BUS\|FPE |

The snapshot is taken first (`Resolve` calls `BeforeLaunch`): the mask is widened only when the plan is Active, the gate is
device verified **and** the snapshot covers a gated signal. A `NativeUnavailable` (library missing) or `NothingToGate` snapshot
keeps ABRT|ILL|TRAP (plus FPE on arm) even with `DeviceVerified` true.

**The install-after-launch window**: the install must follow the launch (it has to sit in front of the SDK's handlers), so a
widened mask is already in effect when `AfterLaunch` runs. If `bgcg_install` then throws or returns 0, the SDK runs with SEGV|BUS
and no gate: caught NullReferenceExceptions become false native crashes. The window is small (snapshot succeeded, install did
not) and is not closed by this design; it is the install-after-launch window to watch in the device matrix of section 9.

So the shipped default stays what it is until someone flips `CrashGateEvidence.DeviceVerified` after the device matrix in
section 9 passed. An explicit embedder mask always wins and is validated by `CrashSignalMask.ToOptionValue`. While `DeviceVerified` is false the
gate is inert for explicit masks too: `Resolve` takes no snapshot, makes no install call and returns plan Off with the
embedder's mask unchanged (pinned by `AnExplicitMaskKeepsTheGateInertWhileTheGateIsNotDeviceVerified`). An explicit mask
containing SEGV/BUS with the gate Off is the embedder's informed choice (documented trade-off, unchanged).

## 8. Apple notes (not verified, plan Off)

* Mono on iOS (net8/net9) installs BSD handlers and also takes `EXC_MASK_BAD_ACCESS | EXC_MASK_ARITHMETIC` at task level
  (`mini-darwin.c:68-93`) [R 2.6, 7]; CoreCLR and NativeAOT on Apple use Mach exceptions, so a managed NRE never becomes a
  SIGSEGV there and a BSD-signal gate has nothing to do [R 4]. A Bugsee **Mach** handler would see `EXC_BAD_ACCESS` for every
  managed NRE before any BSD gate could act; Sentry disables the Mach bad-access/arithmetic monitors for exactly this
  [C 3.4]. The recommendation for the iOS option `CrashHandlerType` under a managed runtime is therefore BSD only (the SDK's own
  DOTNET default leaves SEGV/BUS out too). This is documentation, not code, because the Mach monitor lives in the SDK.
* Mono's non-recoverable chaining on Apple ends in `SIG_DFL` plus `raise`; macOS has no `sigtimedwait`, so the Android
  "consume the pending signal" step does not exist there. A gate that forwards first on Apple could therefore kill the process
  before the SDK reported a genuine native null dereference. Datadog avoids this with a managed-PC check through Mono symbols
  [C 4], which is not available to us on iOS. Until that is solved and device verified (sentry-dotnet#5493 shows physical
  devices on iOS 26.3+ behaving differently from the simulator [C 3.5]) the planner refuses Apple (row 8).
* `sigaltstack`: untouched on Apple too. Unhandled managed exception on iOS ends in the host's `abort()`; that duplicate
  (`xamarin_unhandled_exception_handler`) is P5's, not a SEGV problem [C 9.4].

## 9. Verification status (honest)

Ran (host and containers, no device):

* The managed unit tests, including the shared vector table (`native/tests/predicate-vectors.txt`, checked by both the C
  harness and `CrashGateVectorTests`; SIGFPE lines use the symbolic `FPE_INTDIV`/`FPE_INTOVF`, so each side uses its own
  platform value: the managed predicate is scoped to the Linux/Android values 1 and 2).
* The C harness on the Mac (`scripts/test-crashgate-host.sh`, Apple clang, arm64): real signals in forked child processes (a
  fake "runtime" handler recovers by moving the PC; a fake that does not; a native-looking fault; real altstack kept). ALL PASSED.
  The same script with `CFLAGS_EXTRA='-arch x86_64'` (Rosetta) passes the integer-division case; its `x86 raise(SIGFPE) goes to
  the SDK without the runtime` case fails there (a raised SIGFPE arrives with si_code 7, the Darwin `FPE_INTDIV`, under Rosetta;
  natively it is 0). That is a Rosetta artifact of the harness, not a gate bug on any shipped platform, and it is unverified.
* Linux arm64 in a container (`scripts/test-crashgate-linux-docker.sh`, image `bugsee/gh-actions-runner:2.337.0`, gcc, aarch64):
  ALL PASSED, including the `RAW block` case, which is the raw `rt_sigprocmask` path (it does not exist on macOS).
  Linux x86_64 was not run natively. Under linux/amd64 qemu emulation `x86 raise(SIGFPE) goes to the SDK without the runtime`
  failed (marks="R"); whether that is an emulation artifact or a real `si_code` issue is unverified, so x86 SIGFPE gating on
  Linux is covered only by the integer-division case and the shared vectors.
* NDK cross-compile of the C core for the four ABIs (`scripts/test-crashgate-ndk.sh`, NDK 28.2, android26: aarch64, armv7a,
  x86_64, i686): all four compile and link with `-Wall -Wextra -Werror`. Compile and link only; nothing was run.

Everything on iOS is unverified, because the iOS native half does not exist (section 3).

**Not verified on any device or emulator**: Mono's real handler returning with a changed
context on arm64/x86_64 Android; libsigchain interaction; debuggerd re-send while blocked; API 26 to 35 behaviour; the
`AndroidNativeLibrary` packaging; MAUI app with caught NRE producing no crash report and a real `kill -11`/native null
dereference still producing one (plan 5.5 device scenarios D-A, "NRE handled", "NRE unhandled", "native SEGV from P/Invoke",
"divide by zero"); everything on iOS (deferred). `CrashGateEvidence.DeviceVerified` therefore stays `false`.

Device matrix that flips it (for V): android-arm64 and x86_64 emulator x Debug/Release x Mono (net8, net9) x API 26, 33, 35:
caught NRE -> no crash on relaunch; native `*(int*)0 = 1` from a P/Invoke -> one crash; native `*(int*)0x100000 = 1` -> one
crash; `abort()` -> one crash; x86_64 divide by zero -> no crash.

## 10. Files

| Path | What |
|---|---|
| `src/Bugsee/Internal/Crash/**` | pure decision code, the seam, the controller, the interop, the evidence constants |
| `src/Bugsee.Android.Bindings/crashgate/native/` | `bgcg.h`, `bgcg_core.c` (the only signal code), `tests/harness.c`, `scripts/test-crashgate-host.sh`, `scripts/test-crashgate-linux-docker.sh`, `scripts/test-crashgate-ndk.sh` |
| `src/Bugsee.iOS.Bindings/crashgate/` | does not exist: the iOS native half is deferred (section 3) |
| `tests/Bugsee.Tests/Crash/**` | host unit tests, docs test, the test that runs the C harness |
| `docs/facade/p7-crashgate-requests.md` | everything that needs another module's file |
