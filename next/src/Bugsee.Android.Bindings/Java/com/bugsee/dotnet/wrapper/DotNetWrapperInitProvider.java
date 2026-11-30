package com.bugsee.dotnet.wrapper;

import com.bugsee.library.BugseeExtensionInitProviderBase;

/**
 * Registers the wrapper before Application.onCreate and before the SDK's own provider
 * (declared with android:initOrder="200"; the core provider is 100). The base class wires the
 * global context first.
 *
 * The class name must NOT match ^.*\.Bugsee[A-Za-z0-9_]+InitProvider$ (older Gradle plugins strip
 * such providers) and must not be one of the plugin's exact-name strip list. Both are guarded by
 * tests in tests/Bugsee.Android.Bindings.Tests.
 */
public final class DotNetWrapperInitProvider extends BugseeExtensionInitProviderBase {
    @Override
    protected boolean onExtensionCreate() {
        try {
            DotNetWrapper.register();
        } catch (final Throwable t) {
            // Never fail the host app's start-up over this; the class name is all we log.
            DotNetWrapper.logFailure("setWrapper", t);
        }
        return true;
    }
}
