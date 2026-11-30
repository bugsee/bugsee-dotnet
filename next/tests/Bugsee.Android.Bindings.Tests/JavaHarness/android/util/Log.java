package android.util;

import java.util.ArrayList;
import java.util.List;

/**
 * Host-JVM stand-in for android.util.Log. It sits ahead of android.jar on the harness classpath
 * (the real stubs throw "Stub!") and records every line so the harness can assert on what the
 * adapter logs.
 */
public final class Log {
    public static final List<String> LINES = new ArrayList<>();

    private Log() {
    }

    public static synchronized int w(final String tag, final String msg) {
        LINES.add(tag + ": " + msg);
        return 0;
    }
}
