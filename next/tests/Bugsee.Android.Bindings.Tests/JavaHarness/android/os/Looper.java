package android.os;

/**
 * Host-JVM stand-in for android.os.Looper (the real stubs throw "Stub!"). The harness flips
 * {@link #onMain} to simulate a call arriving on the main thread.
 */
public final class Looper {
    public static volatile boolean onMain = false;
    private static final Looper MAIN = new Looper();
    private static final Looper OTHER = new Looper();

    private Looper() {
    }

    public static Looper getMainLooper() {
        return MAIN;
    }

    public static Looper myLooper() {
        return onMain ? MAIN : OTHER;
    }
}
