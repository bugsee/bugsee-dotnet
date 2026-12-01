# P7 crash gate: requests to other modules

P7 edits none of these files. Each is a request to the owner.

## To P2 (CrashHandlerStrategy, launch path)

Wire the two calls documented in `p7-crashgate.md` section 6, inline and synchronous, never posted, never throwing:

1. Before building the launch options: `CrashGateHook.Resolve(requestedStrategy, platform, apiLevel, explicitMask)`; pass
   `resolution.EffectiveMask` as the crash-signals option. Resolve takes the snapshot itself (before the mask is final) and
   widens the mask only if the snapshot covers the gated signals.
2. Immediately after the native launch returned: `resolution.Controller!.AfterLaunch()` (no separate `BeforeLaunch` call needed).

Until then the gate is inert and the default mask stays ABRT|ILL|TRAP.

## To P1 (Android bindings packaging)

Package `crashgate/native/bgcg_core.c` for the four Android ABIs as an `AndroidNativeLibrary` (compile and link verified
with the NDK only; packaging is not verified).

## To V (device verification)

Run the device matrix in `p7-crashgate.md` section 9; only then may `CrashGateEvidence.DeviceVerified` become `true`.
