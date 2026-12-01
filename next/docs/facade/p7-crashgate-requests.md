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
