package com.bugsee.dotnet.wrapper;

import android.os.Looper;
import android.util.Log;

import com.bugsee.library.Bugsee;
import com.bugsee.library.contracts.common.DataRequestResultCallback;
import com.bugsee.library.contracts.internal.BugseeWrapper;
import com.bugsee.library.contracts.internal.BugseeWrapperChannel;
import com.bugsee.library.contracts.internal.DataRequestTypes;
import com.bugsee.library.contracts.lifecycle.LifecycleEvents;
import com.bugsee.library.contracts.reporting.Report;

import java.util.Collections;
import java.util.HashMap;
import java.util.Map;
import java.util.concurrent.ConcurrentHashMap;
import java.util.concurrent.ScheduledExecutorService;
import java.util.concurrent.ScheduledFuture;
import java.util.concurrent.ScheduledThreadPoolExecutor;
import java.util.concurrent.ThreadFactory;
import java.util.concurrent.TimeUnit;
import java.util.concurrent.atomic.AtomicBoolean;

/**
 * The BugseeWrapper registered with the SDK. It is a process singleton so that the identity,
 * the managed delegate, the channel and the secure rectangle snapshots outlive any one managed
 * object. Registration happens natively from {@link DotNetWrapperInitProvider}, before the
 * managed runtime exists (workbook 2.1/2.2); the managed layer attaches a
 * {@link WrapperDelegate} later and refines the identity.
 *
 * Nothing taken from a native exception message or a user value is ever logged or rethrown
 * here: only the operation and the exception class name (workbook 1.6).
 */
public final class DotNetWrapper implements BugseeWrapper {
    private static final String TAG = "BugseeDotNet";

    /**
     * SDK-INTERNAL thread name of the bounded early-crash-recovery report handler (Android sync
     * report 5.3/5.4): the SDK runs the hooks there with isTerminating=false, caps the wait at
     * 3 s, does not await the completion and may run it inline on the main thread inside
     * Application.onCreate. The managed runtime cannot serve it, so the hooks complete natively.
     * Read from the pinned classes.jar by a test so a rename fails the suite.
     */
    public static final String BOUNDED_REPORT_HANDLER_THREAD = "bugsee-report-handler-bounded";

    /**
     * Native safety net for a managed reply that never comes. The SDK already answers null itself
     * DataRequestTypes.VIEW_HIERARCHY_TIMEOUT_MS (500 ms) after requestData RETURNS
     * (ViewHierarchyBuilder.requestAdditionalData, 7.6.1) and guards that answer, so this watchdog
     * is a backstop that does not depend on the main looper (for example when managed code blocks
     * main inside the call). It is armed before the delegate call at 400 ms, which trades about
     * 100 ms of managed budget for that independence.
     */
    static final long REQUEST_DATA_WATCHDOG_MS = 400L;

    /**
     * Report hooks: the SDK waits for a live handler's completion up to ReportHandlerCallbackTimeout
     * (default 30 s) per handler and caps the wrapper-plus-application chain at 60 s
     * (ReportHandler Javadoc, sync report 8.1). The wrapper runs first, so a wrapper that eats its
     * whole 30 s leaves the application handler 30 s of the chain. 20 s is chosen below the default
     * per-handler budget and leaves 40 s of the chain to the application handler. The budget is
     * configurable by the embedder, so if it is set lower the SDK's own timer simply fires first;
     * this watchdog only guarantees the wrapper never relies on managed code alone. Documented
     * numbers, not measured on a device.
     */
    static final long REPORT_HOOK_WATCHDOG_MS = 20_000L;

    private static volatile long sRequestDataWatchdogMs = REQUEST_DATA_WATCHDOG_MS;
    private static volatile long sReportHookWatchdogMs = REPORT_HOOK_WATCHDOG_MS;

    /** Test hook: shorten the watchdog bounds so a JVM harness need not wait 20 s. Not bound to .NET. */
    public static void setWatchdogBoundsForTesting(final long requestDataMs, final long reportHookMs) {
        sRequestDataWatchdogMs = requestDataMs;
        sReportHookWatchdogMs = reportHookMs;
    }

    private static final class WatchdogHolder {
        static final ScheduledThreadPoolExecutor EXECUTOR = create();

        private static ScheduledThreadPoolExecutor create() {
            final ScheduledThreadPoolExecutor executor = new ScheduledThreadPoolExecutor(1, new ThreadFactory() {
                @Override
                public Thread newThread(final Runnable r) {
                    final Thread t = new Thread(r, "bugsee-dotnet-watchdog");
                    t.setDaemon(true);
                    return t;
                }
            });
            executor.setRemoveOnCancelPolicy(true);
            return executor;
        }
    }

    /**
     * Derived from the SDK's own constants, never hand-written: everything up to and including
     * the last dot of a known event name.
     */
    private static final String LIFECYCLE_PREFIX = derivePrefix(LifecycleEvents.Launching);

    private static final DotNetWrapper INSTANCE = new DotNetWrapper();

    /**
     * The latest channel the SDK handed us. Static on purpose: the managed forwarders read it
     * from here on every call, so a channel superseded by a re-registration is never kept
     * (workbook 5.1 trap).
     */
    private static volatile BugseeWrapperChannel sChannel;

    /** Immutable identity snapshot; replaced as a whole, never mutated. */
    private static final class Identity {
        final String version;
        final String build;
        final Map<String, String> context;

        Identity(final String version, final String build, final Map<String, String> context) {
            this.version = version;
            this.build = build;
            this.context = context;
        }
    }

    private volatile Identity mIdentity =
            new Identity(WrapperVersion.VERSION, WrapperIdentity.UNKNOWN, Collections.<String, String>emptyMap());
    private volatile WrapperDelegate mDelegate;

    /** Per display secure rectangle buffers, each an immutable snapshot (workbook 6.4). */
    private final ConcurrentHashMap<Integer, int[]> mSecureRectangles = new ConcurrentHashMap<>();

    private DotNetWrapper() {
    }

    // ---------------------------------------------------------------- managed-facing API

    public static DotNetWrapper getInstance() {
        return INSTANCE;
    }

    /** The wrapper type string, for the managed layer to read instead of keeping its own copy. */
    public static String getWrapperTypeString() {
        return WrapperIdentity.TYPE;
    }

    /** The channel from the latest registration, or null before the SDK delivered one. */
    public static BugseeWrapperChannel getChannel() {
        return sChannel;
    }

    /** Attach (or clear, with null) the managed implementation. */
    public void setDelegate(final WrapperDelegate delegate) {
        mDelegate = delegate;
    }

    /**
     * Refine identity once the managed runtime is up. Null or empty version/build become
     * "unknown" (3.3). The context keeps only String to String entries; anything else is dropped,
     * not stringified (3.2). The wrapper instance and its channel are unchanged.
     */
    public void refineIdentity(final String version, final String build, final Map<?, ?> context) {
        final Map<String, String> copy = new HashMap<>();
        if (context != null) {
            for (final Map.Entry<?, ?> entry : context.entrySet()) {
                final Object key = entry.getKey();
                final Object value = entry.getValue();
                if (key instanceof String && value instanceof String) {
                    copy.put((String) key, (String) value);
                }
            }
        }
        mIdentity = new Identity(orUnknown(version), orUnknown(build), Collections.unmodifiableMap(copy));
    }

    /**
     * Publish the secure rectangle buffer for a display: [version, count, l, t, r, b, ...]. The
     * array is copied; the caller keeps ownership of its own. Null clears the display.
     */
    public void publishSecureRectangles(final int display, final int[] buffer) {
        if (buffer == null) {
            mSecureRectangles.remove(display);
        } else {
            mSecureRectangles.put(display, buffer.clone());
        }
    }

    /**
     * Tell the SDK the managed side has published what it needs to publish. Releases the
     * startup hold when the application opted into it, and is harmless otherwise.
     */
    public static void notifyWrapperReady() {
        final BugseeWrapperChannel channel = sChannel;
        if (channel == null) {
            return;
        }
        try {
            channel.onWrapperReady();
        } catch (final Throwable t) {
            logFailure("onWrapperReady", t);
        }
    }

    /** Register the singleton with the SDK. Called from the provider. */
    static void register() {
        Bugsee.setWrapper(INSTANCE);
    }

    // ---------------------------------------------------------------- BugseeWrapper

    @Override
    public String getWrapperType() {
        return WrapperIdentity.TYPE;
    }

    @Override
    public String getWrapperVersion() {
        return mIdentity.version;
    }

    @Override
    public String getWrapperBuild() {
        return mIdentity.build;
    }

    @Override
    public Map<String, String> getContext() {
        return mIdentity.context;
    }

    @Override
    public void onWrapperChannelAvailable(final BugseeWrapperChannel channel) {
        // Store first and return (workbook 5.1.1). Nothing else, the SDK holds its lock.
        sChannel = channel;
    }

    @Override
    public void onLifecycleEvent(final String eventType, final Object data) {
        final WrapperDelegate delegate = mDelegate;
        if (delegate == null || eventType == null) {
            return;
        }
        final String name = eventType.startsWith(LIFECYCLE_PREFIX)
                ? eventType.substring(LIFECYCLE_PREFIX.length())
                : eventType;
        try {
            delegate.onLifecycleEvent(name, data);
        } catch (final Throwable t) {
            logFailure("onLifecycleEvent", t);
        }
    }

    @Override
    public void requestData(final String dataType, final DataRequestResultCallback callback) {
        if (callback == null) {
            return;
        }
        final WrapperDelegate delegate = mDelegate;
        if (delegate == null || !DataRequestTypes.VIEW_HIERARCHY.equals(dataType)) {
            callback.onResult(null);
            return;
        }
        final AtomicBoolean replied = new AtomicBoolean(false);
        final Watchdog watchdog = new Watchdog();
        final DataRequestResultCallback guarded = new DataRequestResultCallback() {
            @Override
            public void onResult(final String data) {
                if (replied.compareAndSet(false, true)) {
                    watchdog.cancel();
                    callback.onResult(data);
                }
            }
        };
        // Armed before the call so a managed side that blocks inside it is covered too. No lock is held.
        watchdog.arm(sRequestDataWatchdogMs, new Runnable() {
            @Override
            public void run() {
                guarded.onResult(null);
            }
        });
        try {
            delegate.requestData(dataType, guarded);
        } catch (final Throwable t) {
            logFailure("requestData", t);
            guarded.onResult(null);
        }
    }

    @Override
    public int[] getSecureRectangles(final int display) {
        // Pure map read, no managed call: this runs on the capture thread.
        return mSecureRectangles.get(display);
    }

    @Override
    public void onBeforeReportCreated(final Report report, final boolean isTerminating,
                                      final Runnable completionCallback) {
        final Watchdog watchdog = new Watchdog();
        final Runnable done = once(completionCallback, watchdog);
        final WrapperDelegate delegate = mDelegate;
        // Also complete natively on the bounded early-crash-recovery path (see BOUNDED_REPORT_HANDLER_THREAD).
        // A terminating process may already have lost the managed runtime (workbook 8.1.1), and
        // with no delegate there is nothing to ask: complete natively in both cases.
        if (delegate == null || isTerminating || report == null || isBoundedRecoveryPath()) {
            done.run();
            return;
        }
        watchdog.arm(sReportHookWatchdogMs, done);
        try {
            delegate.onBeforeReportCreated(report, done);
        } catch (final Throwable t) {
            logFailure("onBeforeReportCreated", t);
            done.run();
        }
    }

    @Override
    public void onAfterReportCreated(final Report report, final boolean isTerminating,
                                     final Runnable completionCallback) {
        final Watchdog watchdog = new Watchdog();
        final Runnable done = once(completionCallback, watchdog);
        final WrapperDelegate delegate = mDelegate;
        if (delegate == null || isTerminating || report == null || isBoundedRecoveryPath()) {
            done.run();
            return;
        }
        watchdog.arm(sReportHookWatchdogMs, done);
        try {
            delegate.onAfterReportCreated(report, done);
        } catch (final Throwable t) {
            logFailure("onAfterReportCreated", t);
            done.run();
        }
    }

    // ---------------------------------------------------------------- helpers

    /**
     * True on the bounded early-crash-recovery path: the SDK's bounded thread, or the main
     * thread (a live report handler never runs on main, sync report 5.4).
     */
    static boolean isBoundedRecoveryPath() {
        if (BOUNDED_REPORT_HANDLER_THREAD.equals(Thread.currentThread().getName())) {
            return true;
        }
        final Looper main = Looper.getMainLooper();
        return main != null && Looper.myLooper() == main;
    }

    static void logFailure(final String operation, final Throwable t) {
        // Operation and exception class only: a message may carry the very value a filter removes.
        Log.w(TAG, operation + " failed: " + t.getClass().getName());
    }

    private static String derivePrefix(final String knownEventName) {
        return knownEventName.substring(0, knownEventName.lastIndexOf('.') + 1);
    }

    private static String orUnknown(final String value) {
        return value == null || value.isEmpty() ? WrapperIdentity.UNKNOWN : value;
    }

    private static Runnable once(final Runnable inner) {
        return once(inner, null);
    }

    /** Runs inner at most once, from whichever caller (managed code or the watchdog) gets there first. */
    private static Runnable once(final Runnable inner, final Watchdog watchdog) {
        final AtomicBoolean ran = new AtomicBoolean(false);
        return new Runnable() {
            @Override
            public void run() {
                if (ran.compareAndSet(false, true)) {
                    if (watchdog != null) {
                        watchdog.cancel();
                    }
                    if (inner != null) {
                        inner.run();
                    }
                }
            }
        };
    }

    /**
     * One-shot timer on a shared daemon thread (never the main thread). Holds no lock while the
     * action runs; the action is itself once-guarded, so a managed completion that arrives later
     * is a no-op. If the timer cannot be created the call simply has no native safety net.
     */
    private static final class Watchdog {
        private volatile ScheduledFuture<?> mFuture;

        void arm(final long delayMs, final Runnable action) {
            try {
                final ScheduledExecutorService executor = WatchdogHolder.EXECUTOR;
                mFuture = executor.schedule(new Runnable() {
                    @Override
                    public void run() {
                        try {
                            action.run();
                        } catch (final Throwable t) {
                            logFailure("watchdog", t);
                        }
                    }
                }, delayMs, TimeUnit.MILLISECONDS);
            } catch (final Throwable t) {
                logFailure("watchdog arm", t);
            }
        }

        void cancel() {
            final ScheduledFuture<?> future = mFuture;
            if (future != null) {
                future.cancel(false);
            }
        }
    }
}
