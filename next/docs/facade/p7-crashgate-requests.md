# P7 crash gate: requests to other modules

P7 edits none of these files. Each is a request to the owner.

## To P2 (CrashHandlerStrategy, launch path)

Wire the two calls documented in `p7-crashgate.md` section 6, inline and synchronous, never posted, never throwing:

1. Before building the launch options: `CrashGateHook.Resolve(requestedStrategy, platform, apiLevel, explicitMask)`; pass
   `resolution.EffectiveMask` as the crash-signals option. Resolve takes the snapshot itself (before the mask is final) and
   widens the mask only if the snapshot covers the gated signals.
2. Immediately after the native launch returned: `resolution.Controller!.AfterLaunch()` (no separate `BeforeLaunch` call needed).

DONE (red 9afdfbb, green after it): `LaunchOptionsTranslator.Translate` takes a `CrashGateResolver` (default `CrashGateLaunch.Android`, which calls
`CrashGateHook.Resolve` with the real runtime and `Build.VERSION.SdkInt`; iOS never resolves a gate), uses `EffectiveMask` only when the
embedder gave no mask and the resolved plan is Active, and `LaunchPlan.CrashGate` carries the controller; `LifecycleController` calls
`AfterLaunch()` inline right after `_native.Launch` returned, never throwing, and not after a throwing launch.

The gate is still INERT in this build, deliberately: (1) `CrashHandlerStrategy` defaults to `Default`, which the planner answers with Off;
(2) `CrashGateEvidence.DeviceVerified` is false, so even an Active plan keeps ABRT|ILL|TRAP (+FPE on arm); (3) `libbugseecrashgate.so` is not
packaged (request to P1 below), so an Active plan would end in `NativeUnavailable` and keep the old mask. With default options a real native
SEGV is therefore still NOT reported (Android emulator evidence in verification.md, finding 6) and a caught NRE is not reported either.
NOT VERIFIED on a device: that SEGV is reported and a caught NRE is not with the gate active; this needs the packaging and the device matrix of
`p7-crashgate.md` section 9. Known residual risk when it is enabled: the mask is widened before `AfterLaunch` installs the gate (install-after-launch window, section 7).

## To P1 (Android bindings packaging)

Package `crashgate/native/bgcg_core.c` for the four Android ABIs as an `AndroidNativeLibrary` (compile and link verified
with the NDK only; packaging is not verified).

## To V (device verification)

Run the device matrix in `p7-crashgate.md` section 9; only then may `CrashGateEvidence.DeviceVerified` become `true`.

## Open items before the gate can be activated (PR #10 review, re-checked)

- Stop and relaunch. `LifecycleController` calls `AfterLaunch` after every native launch (wired, see above), but nothing calls
  `CrashGateController.Uninstall` on stop. FIXED in the native part (red/green in `crashgate/native/tests/harness.c`): `bgcg_install` no longer trusts a
  stale `installed` flag; if the current handler is not the gate (the SDK put its saved handler back on stop and installed a new one on the next
  launch) it takes the new SDK handler and goes in front again, so a relaunch is gated. STILL OPEN: the stop path does not call `Uninstall`, so
  after a stop that does NOT restore the SDK's handler the gate stays in front of a stale `s->sdk` until the next install refreshes it
  (`bgcg_install` keeps a slot that is still the gate). NOT VERIFIED on a device: what the Android SDK's stop does to the signal handlers. Decide
  and device-test (matrix in `p7-crashgate.md` section 9) before `DeviceVerified` becomes true.
- `pending`, `pending_ip` and `pending_sp` are now accessed with relaxed/acquire/release atomics (no data race, no torn flag). The pair is
  still not one atomic unit; a false match needs the same ip AND sp from two threads, which two live stacks cannot give. Per-thread state
  (TLS) was rejected: TLS access in a signal handler of a dlopen'ed library may allocate on bionic.
- The gate stays unreachable (`DeviceVerified = false`, library not packaged) as before.
