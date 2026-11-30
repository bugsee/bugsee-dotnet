# P2 lifecycle: requests to other modules

Nothing here was changed by P2; these are files owned by others.

## To P1 (bindings)

1. Bind \`getLaunchOptions\` on Android (\`Bugsee.getLaunchOptions()\`, \`OptionsContainer\`) and \`+[Bugsee getLaunchOptions]\` / \`+[Bugsee getHostLaunchOptions]\` on iOS (row A8).
2. MSBuild property for the Android startup hold: \`BugseeAndroidStartupHold\` (default \`true\`). When \`false\`, the package must not add the \`com.bugsee.wrapper-hold\`
   meta-data (or must set it to \`false\`). Mechanism suggestion: build the manifest entry from the property in the bindings package. The entry is OFF today and is turned ON in
   \`src/Bugsee.Android.Bindings/Native/AndroidManifest.xml\` together with the phase (b) Android lifecycle seam (the plan makes P2 open that change and P1 review the manifest line); the property then replaces the literal.
3. Update \`src/Bugsee.Android.Bindings/docs/binding-surface.md\` "Startup hold" (state stays OFF until the phase (b) Android seam exists; the managed release option exists).

## To G0

1. README decisions table lines (see the end of \`p2-lifecycle.md\`).
2. \`FacadeSweep\` cannot sweep \`WaitUntilLaunchedAsync\` against a working Android fake (it would wait forever by design); P2 sweeps only neutral and throwing seams.
3. Delegates: \`PublicDocumentationTests\` and the nullability rule of \`DesignRuleTests\` fail for ANY public delegate (the generated ctor, Invoke, BeginInvoke, EndInvoke
   have no XML doc and no nullable annotation). Please skip compiler-generated delegate members in those guards; then P2 (and others) can restore the old named delegates
   \`BugseeLifecycleEventHandler\` and \`BugseeLaunchContextProviderHandler\` for exact source compatibility. Until then P2 uses \`Action<BugseeLifecycleEventType>\` and \`Func<object>\`.
