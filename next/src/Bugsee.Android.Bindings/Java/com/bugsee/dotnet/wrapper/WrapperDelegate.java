package com.bugsee.dotnet.wrapper;

import com.bugsee.library.contracts.common.DataRequestResultCallback;
import com.bugsee.library.contracts.reporting.Report;

/**
 * The small, non-generic surface the managed runtime implements. The Java adapter
 * ({@link DotNetWrapper}) is the only thing registered with the SDK and forwards to this.
 *
 * Everything here is called from SDK threads, never assume the main thread unless noted.
 * An implementation must not throw: the adapter catches Throwable and logs the exception
 * class name only (workbook 1.6), but a throw costs the contribution.
 */
public interface WrapperDelegate {
    /**
     * An SDK lifecycle event. The "com.bugsee.lifecycle." prefix has already been stripped
     * (once) by the adapter; an event whose name did not carry the prefix is forwarded
     * unchanged. Called off the main thread. Data may be null.
     */
    void onLifecycleEvent(String name, Object data);

    /**
     * A data request. Only the view-hierarchy request is ever forwarded; any other type is
     * answered null by the adapter. Called on the main thread. The implementation must reply
     * (null is a valid reply) within the SDK budget; the callback is guarded so a second reply
     * is dropped.
     */
    void requestData(String dataType, DataRequestResultCallback callback);

    /**
     * Report handler hook, before creation. Never called for a terminating process or on the SDK's
     * bounded early-crash-recovery path (thread bugsee-report-handler-bounded, or the main thread;
     * the SDK does not await the completion there), where the adapter completes natively without
     * calling .NET (workbook 8.1.1, sync report 5.3/5.4). Called on a live handler thread, never main. The completion MUST be run, even on failure;
     * the adapter guards it so that running it twice is harmless.
     */
    void onBeforeReportCreated(Report report, Runnable completion);

    /** Report handler hook, after creation. Same rules as {@link #onBeforeReportCreated}. */
    void onAfterReportCreated(Report report, Runnable completion);
}
