package com.bugsee.dotnet.wrapper;

/**
 * The wrapper's identity facts. This is the ONE place in the Android binding that
 * spells the wrapper type string (workbook 2.4.3). The managed layer reads it through
 * {@link DotNetWrapper#getWrapperTypeString()} rather than keeping its own copy.
 *
 * The value matches what the iOS side must pass as wrapper_info.type for the SDK's .NET crash
 * defaults. Whether the backend wants the same string for the registered wrapper type is an open
 * question recorded in docs/binding-surface.md.
 */
final class WrapperIdentity {
    /** Wrapper type registered with the SDK. Never empty. */
    static final String TYPE = "dotnet";

    /** Used for any identity fact that is missing: never an empty string (workbook 3.3). */
    static final String UNKNOWN = "unknown";

    private WrapperIdentity() {
    }
}
