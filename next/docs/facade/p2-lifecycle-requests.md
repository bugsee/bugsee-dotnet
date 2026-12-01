# P2 lifecycle: requests to other modules

P2 changed files it does not own; each is listed here as an out-of-scope edit for its owner (G0 unless stated) to accept. The one delegated P1 file is the manifest hold line (`Bugsee.Android.Bindings/Native/AndroidManifest.xml`, flipped in phase b). The rest of this file lists requests to other modules.

## Out-of-scope edits made by P2 (owner to accept)

| File | Change (commits) |
|---|---|
| `src/Bugsee/Internal/Adapters/iOS/IosAdapterCore.cs` | new `DeleteCollectedData` forward (0e990db, 6b57818) |
| `src/Bugsee/Platforms/iOS/IosPlatformHost.cs` | new `Current` property; `EnsureStarted` restructured (8142b49) |
| `src/Bugsee/Platforms/Android/AndroidPlatformHost.cs` | comments only (8142b49) |
| `src/Bugsee/Platforms/Android/AndroidWrapperNative.cs` | BEHAVIOUR CHANGE: `NotifyWrapperReady()` no longer throws `NotSupportedException`, it calls the real `DotNetWrapper.NotifyWrapperReady()`, the native half of the hold pairing (36740ab); also comments (8142b49) |
| `src/Bugsee/Internal/Adapters/Android/AndroidAdapterCore.cs` | doc comment only: the stale "hold is currently OFF in the bindings manifest" sentence corrected, the manifest is ON and the seam exists (8e2fed1) |
| `tests/Bugsee.Tests/Adapters/iOS/IosFakes.cs` | fake extended for the new forward (0e990db) |
| `tests/Bugsee.Tests/Adapters/iOS/IosLifecycleAndChannelTests.cs` | tests for the delete forward (0e990db) |

Decision on P1's edit of `src/Bugsee/Platforms/iOS/BindingChannelNative.cs` (P1 request row 0): P2 ACCEPTS it, together with the binding retype (`IBGSBreadcrumb`, `NSObject` cast for `SetValueForKey`). It is required to compile against the retyped bindings and fixes a real runtime bug in the old class typing. G0 is informed as file owner and may object, but P2 does not revert it.

## To P1 (bindings)

1. DONE by P1 (used in phase b): \`getLaunchOptions\` on Android and both option reads on iOS (row A8).
1b. Bind the Android enum classes \`com.bugsee.library.contracts.options.FrameRate\` and \`VideoQuality\` (the \`Metadata.xml\` whitelist of the options package drops them). Phase (b) builds
   them by Java reflection in \`Platforms/Android/Facade/Lifecycle/AndroidOptionValues.cs\` (\`fromIntValue(int)\`); a typed binding would replace the reflection and let the compiler check them.
2. MSBuild property for the Android startup hold: \`BugseeAndroidStartupHold\` (default \`true\`). When \`false\`, the package must not add the \`com.bugsee.wrapper-hold\`
   meta-data (or must set it to \`false\`). The entry is now ON as a literal in \`src/Bugsee.Android.Bindings/Native/AndroidManifest.xml\` (P2 flipped it with the seam, as the plan delegates; P1 to review the line);
   the property would replace the literal. Without it the only opt-out is the app manifest override.
3. Update \`src/Bugsee.Android.Bindings/docs/binding-surface.md\` "Startup hold": it still says "Current state: OFF, until the facade lands" and that nothing in \`next/src/Bugsee\` calls \`notifyWrapperReady\`.
   Both are now false (the caller exists and the hold is ON). P2 did not edit that P1 document.

## To G0

1. README decisions table lines (see the end of \`p2-lifecycle.md\`).
2. \`FacadeSweep\` cannot sweep \`WaitUntilLaunchedAsync\` against a working Android fake (it would wait forever by design); P2 sweeps only neutral and throwing seams.
3. Delegates: \`PublicDocumentationTests\` and the nullability rule of \`DesignRuleTests\` fail for ANY public delegate (the generated ctor, Invoke, BeginInvoke, EndInvoke
   have no XML doc and no nullable annotation). Please skip compiler-generated delegate members in those guards; then P2 (and others) can restore the old named delegates
   \`BugseeLifecycleEventHandler\` and \`BugseeLaunchContextProviderHandler\` for exact source compatibility. Until then P2 uses \`Action<BugseeLifecycleEventType>\` and \`Func<object>\`.
