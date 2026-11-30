package com.bugsee.library;

/**
 * The carrier a managed (.NET) exception travels in to {@code Bugsee.logException}: a Throwable whose message is the
 * JSON document the managed layer built (type, frames, inner exceptions). The name and the package are the ones the
 * previous SDK used, so the backend route that recognises them keeps working (facade plan section 6, open question 1).
 *
 * Deliberately inert: it formats nothing, logs nothing and keeps no cause, so no managed value reaches a log line or
 * a second report through this class (privacy rule). A null reason becomes an empty message, never a null. The stack
 * trace the JVM captures at construction can be replaced with {@code setStackTrace} when the managed frames should be
 * what the SDK groups on.
 */
public final class DotnetManagedException extends Exception {
    private static final long serialVersionUID = 1L;

    public DotnetManagedException(String reason) {
        super(reason == null ? "" : reason);
    }
}
