package harness;

import com.bugsee.dotnet.wrapper.DotNetWrapper;
import com.bugsee.dotnet.wrapper.WrapperDelegate;
import com.bugsee.library.contracts.common.DataRequestResultCallback;
import com.bugsee.library.contracts.internal.BugseeWrapperChannel;
import com.bugsee.library.contracts.reporting.Report;

import java.lang.reflect.InvocationHandler;
import java.lang.reflect.Method;
import java.lang.reflect.Proxy;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.HashMap;
import java.util.List;
import java.util.Collections;
import java.util.Map;
import java.util.concurrent.atomic.AtomicReference;

/**
 * Runs the Java adapter on a host JVM, with no Android runtime. args[0] = the expected wrapper
 * type, args[1] = the expected wrapper version, args[2] = the lifecycle event name prefix, args[3] =
 * the view hierarchy request type, all extracted from the SDK or the project by the test.
 * Prints one line per failed check, then "CHECKS n FAILED m".
 */
public final class Harness {
    private static int checks;
    private static final List<String> failures = new ArrayList<>();

    private static void check(final boolean ok, final String what) {
        checks++;
        if (!ok) {
            failures.add(what);
        }
    }

    /** Records what the adapter forwards. */
    static final class RecordingDelegate implements WrapperDelegate {
        final List<String> events = new ArrayList<>();
        final List<Object> eventData = new ArrayList<>();
        final List<String> requests = new ArrayList<>();
        int beforeCalls;
        int afterCalls;
        String mode = "ok";   // ok | throw | double | silent
        DataRequestResultCallback lastCallback;
        Runnable lastCompletion;

        @Override
        public void onLifecycleEvent(final String name, final Object data) {
            events.add(name);
            eventData.add(data);
            if (mode.equals("throw")) {
                throw new IllegalStateException("SECRET-MESSAGE-VALUE");
            }
        }

        @Override
        public void requestData(final String dataType, final DataRequestResultCallback callback) {
            requests.add(dataType);
            lastCallback = callback;
            if (mode.equals("throw")) {
                throw new IllegalStateException("SECRET-MESSAGE-VALUE");
            }
            if (mode.equals("double")) {
                callback.onResult("first");
                callback.onResult("second");
            } else if (mode.equals("ok")) {
                callback.onResult("tree");
            }
        }

        @Override
        public void onBeforeReportCreated(final Report report, final Runnable completion) {
            beforeCalls++;
            lastCompletion = completion;
            report(completion);
        }

        @Override
        public void onAfterReportCreated(final Report report, final Runnable completion) {
            afterCalls++;
            lastCompletion = completion;
            report(completion);
        }

        private void report(final Runnable completion) {
            if (mode.equals("throw")) {
                throw new IllegalStateException("SECRET-MESSAGE-VALUE");
            }
            if (mode.equals("double")) {
                completion.run();
                completion.run();
            } else if (mode.equals("ok")) {
                completion.run();
            }
        }
    }

    static final class Replies implements DataRequestResultCallback {
        // written by the watchdog thread, read by the main thread: synchronized list
        final List<String> values = Collections.synchronizedList(new ArrayList<String>());

        void awaitSize(final int n, final long timeoutMs) throws InterruptedException {
            final long end = System.currentTimeMillis() + timeoutMs;
            while (values.size() < n && System.currentTimeMillis() < end) {
                Thread.sleep(5);
            }
        }

        @Override
        public void onResult(final String data) {
            values.add(String.valueOf(data));
        }
    }

    static class Counter implements Runnable {
        // incremented by the watchdog thread, read by the main thread
        private volatile int runs;

        @Override
        public synchronized void run() {
            runs = runs + 1;
        }

        void awaitRuns(final int n, final long timeoutMs) throws InterruptedException {
            final long end = System.currentTimeMillis() + timeoutMs;
            while (runs < n && System.currentTimeMillis() < end) {
                Thread.sleep(5);
            }
        }
    }

    static Report fakeReport() {
        return (Report) Proxy.newProxyInstance(Harness.class.getClassLoader(), new Class<?>[]{Report.class},
                new InvocationHandler() {
                    @Override
                    public Object invoke(final Object proxy, final Method method, final Object[] a) {
                        return null;
                    }
                });
    }

    public static void main(final String[] args) throws Exception {
        final String expectedType = args[0];
        final String expectedVersion = args[1];
        final String prefix = args[2];
        final String viewHierarchy = args[3];
        final String boundedThread = args[4];
        final DotNetWrapper w = DotNetWrapper.getInstance();
        final Report report = fakeReport();

        // ---- identity (3.1 / 3.2 / 3.3)
        check(expectedType.equals(w.getWrapperType()), "type is the one constant");
        check(expectedType.equals(DotNetWrapper.getWrapperTypeString()), "type string accessor agrees");
        check(expectedVersion.equals(w.getWrapperVersion()), "version is the compile-time constant");
        check("unknown".equals(w.getWrapperBuild()), "build defaults to unknown, never empty");
        check(w.getContext() != null && w.getContext().isEmpty(), "context defaults to an empty map");

        final Map<Object, Object> raw = new HashMap<>();
        raw.put("engine", "mono");
        raw.put("count", Integer.valueOf(3));
        raw.put("flag", Boolean.TRUE);
        raw.put("nothing", null);
        raw.put(Integer.valueOf(7), "numeric key");
        w.refineIdentity("", null, raw);
        check("unknown".equals(w.getWrapperVersion()), "empty version becomes unknown");
        check("unknown".equals(w.getWrapperBuild()), "null build becomes unknown");
        check(w.getContext().size() == 1 && "mono".equals(w.getContext().get("engine")),
                "non-string values and keys are dropped, not stringified");
        w.refineIdentity("9.9.9", "abc123", null);
        check("9.9.9".equals(w.getWrapperVersion()) && "abc123".equals(w.getWrapperBuild()), "identity is refined in place");
        check(w.getContext().isEmpty(), "null context clears it");
        try {
            w.getContext().put("x", "y");
            check(false, "context is read-only");
        } catch (final UnsupportedOperationException expected) {
            check(true, "context is read-only");
        }

        // ---- lifecycle (4.2 / 4.3), including the no delegate case
        w.onLifecycleEvent(prefix + "Launched", null);
        final RecordingDelegate d = new RecordingDelegate();
        w.setDelegate(d);
        w.onLifecycleEvent(prefix + "Launched", "payload");
        w.onLifecycleEvent(prefix + prefix + "Twice", null);
        w.onLifecycleEvent("SomethingElse.Entirely", null);
        w.onLifecycleEvent(prefix + "EventFromANewerSdk", null);
        w.onLifecycleEvent(null, null);
        check(d.events.equals(Arrays.asList("Launched", prefix + "Twice", "SomethingElse.Entirely", "EventFromANewerSdk")),
                "prefix stripped once, unprefixed and unknown names forwarded unchanged; got " + d.events);
        check("payload".equals(d.eventData.get(0)), "event data is forwarded");

        // ---- privacy (1.6): a throwing delegate costs the event, logs the class name only
        android.util.Log.LINES.clear();
        d.mode = "throw";
        w.onLifecycleEvent(prefix + "Stopped", null);
        boolean leaked = false;
        boolean named = false;
        for (final String line : android.util.Log.LINES) {
            leaked |= line.contains("SECRET-MESSAGE-VALUE");
            named |= line.contains("java.lang.IllegalStateException");
        }
        check(!android.util.Log.LINES.isEmpty() && named, "a failure logs the exception class name");
        check(!leaked, "no exception message reaches the log");

        // ---- requestData (7.1)
        d.mode = "ok";
        Replies r = new Replies();
        w.requestData("some-other-type", r);
        check(r.values.equals(Arrays.asList("null")) && !d.requests.contains("some-other-type"),
                "an unknown request type is answered null without calling managed code");
        r = new Replies();
        w.requestData(viewHierarchy, r);
        check(r.values.equals(Arrays.asList("tree")) && d.requests.contains(viewHierarchy), "the view hierarchy request is forwarded");
        d.mode = "double";
        r = new Replies();
        w.requestData(viewHierarchy, r);
        check(r.values.equals(Arrays.asList("first")), "a second reply is dropped; got " + r.values);
        d.mode = "throw";
        r = new Replies();
        w.requestData(viewHierarchy, r);
        check(r.values.equals(Arrays.asList("null")), "a throwing delegate answers null exactly once; got " + r.values);
        w.setDelegate(null);
        r = new Replies();
        w.requestData(viewHierarchy, r);
        check(r.values.equals(Arrays.asList("null")), "no delegate answers null");

        // ---- report handler (8.1)
        w.setDelegate(d);
        d.mode = "ok";
        Counter c = new Counter();
        w.onBeforeReportCreated(report, true, c);
        check(c.runs == 1 && d.beforeCalls == 0, "terminating: completed natively, managed code not called");
        w.onAfterReportCreated(report, true, c);
        check(c.runs == 2 && d.afterCalls == 0, "terminating onAfter: completed natively");
        c = new Counter();
        w.onBeforeReportCreated(report, false, c);
        check(c.runs == 1 && d.beforeCalls == 1, "live: forwarded and completed once");
        d.mode = "double";
        c = new Counter();
        w.onBeforeReportCreated(report, false, c);
        check(c.runs == 1, "completion run twice by managed code still runs once; got " + c.runs);
        d.mode = "throw";
        c = new Counter();
        w.onAfterReportCreated(report, false, c);
        check(c.runs == 1, "a throwing hook still completes; got " + c.runs);
        // bounded early-crash-recovery path: SDK thread name, or main looper; never call .NET
        check(boundedThread.equals(DotNetWrapper.BOUNDED_REPORT_HANDLER_THREAD), "adapter thread name equals the SDK's");
        d.mode = "ok";
        final int beforeB = d.beforeCalls, afterB = d.afterCalls;
        final Counter cb = new Counter();
        final Counter ca = new Counter();
        final Thread t = new Thread(new Runnable() {
            @Override
            public void run() {
                w.onBeforeReportCreated(report, false, cb);
                w.onAfterReportCreated(report, false, ca);
            }
        }, boundedThread);
        t.start();
        t.join();
        check(cb.runs == 1 && ca.runs == 1 && d.beforeCalls == beforeB && d.afterCalls == afterB,
                "bounded thread: completed natively once, delegate not called");
        android.os.Looper.onMain = true;
        final Counter cm = new Counter();
        w.onBeforeReportCreated(report, false, cm);
        w.onAfterReportCreated(report, false, cm);
        android.os.Looper.onMain = false;
        check(cm.runs == 2 && d.beforeCalls == beforeB && d.afterCalls == afterB, "main thread: completed natively, delegate not called");
        w.setDelegate(null);
        c = new Counter();
        w.onBeforeReportCreated(report, false, c);
        check(c.runs == 1, "no delegate (runtime not up): completed natively");
        c = new Counter();
        w.onBeforeReportCreated(null, false, c);
        check(c.runs == 1, "null report completes");

        // ---- native watchdog: a delegate that never replies, or replies late (bounds shortened for the test)
        DotNetWrapper.setWatchdogBoundsForTesting(150, 300);
                w.setDelegate(d);
        d.mode = "silent";
        Replies sr = new Replies();
        w.requestData(viewHierarchy, sr);
        check(sr.values.isEmpty(), "silent delegate: no reply yet");
        sr.awaitSize(1, 5000);
        check(sr.values.equals(Arrays.asList("null")), "silent requestData is answered null by the watchdog; got " + sr.values);
        d.lastCallback.onResult("late");
        check(sr.values.equals(Arrays.asList("null")), "a late managed reply after the watchdog is a no-op; got " + sr.values);
        d.mode = "ok";
        sr = new Replies();
        w.requestData(viewHierarchy, sr);
        Thread.sleep(500);
        check(sr.values.equals(Arrays.asList("tree")), "an in-time reply is not followed by a watchdog null; got " + sr.values);

        d.mode = "silent";
        final AtomicReference<String> runThread = new AtomicReference<String>();
        final Counter sc = new Counter() {
            @Override
            public void run() {
                runThread.set(Thread.currentThread().getName());
                super.run();
            }
        };
        w.onBeforeReportCreated(report, false, sc);
        check(sc.runs == 0, "silent report hook: not completed immediately");
        sc.awaitRuns(1, 5000);
        check(sc.runs == 1, "silent report hook is completed by the watchdog; got " + sc.runs);
        check("bugsee-dotnet-watchdog".equals(runThread.get()), "the watchdog completes off the calling thread; got " + runThread.get());
        d.lastCompletion.run();
        check(sc.runs == 1, "a late managed completion after the watchdog is a no-op; got " + sc.runs);
        final Counter sa = new Counter();
        w.onAfterReportCreated(report, false, sa);
        sa.awaitRuns(1, 5000);
        check(sa.runs == 1, "silent onAfter hook is completed by the watchdog; got " + sa.runs);
        // late (not never): managed code replies after the bound from another thread, exactly once overall
        final Counter lc = new Counter();
        w.onBeforeReportCreated(report, false, lc);
        lc.awaitRuns(1, 5000);
        final Runnable pending = d.lastCompletion;
        pending.run();
        pending.run();
        check(lc.runs == 1, "late reply plus watchdog completes once; got " + lc.runs);
        // a timely reply cancels the watchdog: no second run
        d.mode = "ok";
        final Counter tc = new Counter();
        w.onBeforeReportCreated(report, false, tc);
        Thread.sleep(600);
        check(tc.runs == 1, "a timely reply is not run again by the watchdog; got " + tc.runs);
        DotNetWrapper.setWatchdogBoundsForTesting(400, 20000);

        // ---- channel (5.1.1) and the ready signal
        check(DotNetWrapper.getChannel() == null, "no channel before the SDK delivers one");
        final int[] ready = new int[2];
        final BugseeWrapperChannel a = channel(ready, 0);
        final BugseeWrapperChannel b = channel(ready, 1);
        w.onWrapperChannelAvailable(a);
        check(DotNetWrapper.getChannel() == a, "channel stored");
        w.onWrapperChannelAvailable(b);
        check(DotNetWrapper.getChannel() == b, "the latest channel replaces the earlier one");
        DotNetWrapper.notifyWrapperReady();
        check(ready[0] == 0 && ready[1] == 1, "onWrapperReady goes to the latest channel only");

        // ---- secure rectangles (6.4)
        check(w.getSecureRectangles(0) == null, "no rectangles published: null");
        final int[] buf = {5, 1, 0, 0, 10, 10};
        w.publishSecureRectangles(0, buf);
        buf[0] = 99;
        final int[] got = w.getSecureRectangles(0);
        check(got != null && got[0] == 5 && got.length == 6, "published snapshot is a copy, later edits do not leak in");
        check(w.getSecureRectangles(1) == null, "displays are independent");
        w.publishSecureRectangles(0, null);
        check(w.getSecureRectangles(0) == null, "null clears the display");

        // ---- managed-exception carrier (facade F1): a Throwable whose message is the managed JSON document, nothing else
        final String reason = "{\"type\":\"System.InvalidOperationException\",\"frames\":[]}";
        final Throwable carrier = new com.bugsee.library.DotnetManagedException(reason);
        check(carrier.getClass().getSimpleName().equals("DotnetManagedException"), "carrier keeps the name the backend route expects");
        check(reason.equals(carrier.getMessage()), "the reason is the message, unchanged");
        check(carrier.getCause() == null, "no cause: nothing but the reason travels");
        check(new com.bugsee.library.DotnetManagedException(null).getMessage().isEmpty(), "a null reason becomes an empty message, never a null");
        final StringBuilder big = new StringBuilder();
        for (int i = 0; i < 20000; i++) {
            big.append('x');
        }
        check(new com.bugsee.library.DotnetManagedException(big.toString()).getMessage().length() == 20000, "a long reason is not truncated");
        check(carrier.getStackTrace() != null && carrier.getStackTrace().length > 0, "a stack trace is captured by default");
        carrier.setStackTrace(new StackTraceElement[]{new StackTraceElement("App.Type", "Method", "File.cs", 12)});
        check(carrier.getStackTrace().length == 1 && carrier.getStackTrace()[0].getClassName().equals("App.Type"),
                "managed frames can be installed as the stack trace");

        for (final String f : failures) {
            System.out.println("FAIL " + f);
        }
        System.out.println("CHECKS " + checks + " FAILED " + failures.size());
        System.exit(failures.isEmpty() ? 0 : 1);
    }

    static BugseeWrapperChannel channel(final int[] ready, final int index) {
        return (BugseeWrapperChannel) Proxy.newProxyInstance(Harness.class.getClassLoader(),
                new Class<?>[]{BugseeWrapperChannel.class}, new InvocationHandler() {
                    @Override
                    public Object invoke(final Object proxy, final Method method, final Object[] a) {
                        if (method.getName().equals("onWrapperReady")) {
                            ready[index]++;
                        }
                        return null;
                    }
                });
    }
}
