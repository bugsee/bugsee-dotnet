package com.bugsee.dotnet.feedback;

import android.util.Log;

import com.bugsee.library.Bugsee;
import com.bugsee.library.contracts.extensions.Feedback;
import com.bugsee.library.contracts.feedback.FeedbackListener;

/**
 * The only way managed code reaches the feedback add-on. The SDK hands the extension out through the generic
 * {@code Bugsee.ext(Class)}, which is kept out of the binding (generics over an unbound base type); this helper makes
 * that call in Java, once, and forwards the three public feedback calls.
 *
 * Every method is quiet: no extension (the add-on is absent, or the SDK has not created it yet) or a throwing extension
 * is a {@code false}, never an exception into managed code. The only log line names the operation and the exception
 * class, never a message or a value (workbook 1.6).
 */
public final class FeedbackAccess {
    private static final String TAG = "BugseeDotNetFeedback";

    private FeedbackAccess() {
    }

    private static Feedback obtain(final String operation) {
        try {
            return Bugsee.ext(Feedback.class);
        } catch (final Throwable t) {
            logFailure(operation, t);
            return null;
        }
    }

    private static void logFailure(final String operation, final Throwable t) {
        Log.w(TAG, operation + " failed: " + t.getClass().getName());
    }

    /** True when the feedback extension is registered with the SDK right now. */
    public static boolean isAvailable() {
        try {
            return Bugsee.ext(Feedback.class) != null;
        } catch (final Throwable t) {
            return false;
        }
    }

    /** Presents the feedback UI. False when the extension is absent or the call failed. */
    public static boolean show() {
        final Feedback feedback = obtain("show");
        if (feedback == null) {
            return false;
        }
        try {
            feedback.showFeedbackActivity();
            return true;
        } catch (final Throwable t) {
            logFailure("show", t);
            return false;
        }
    }

    /** Sets the greeting shown in an empty conversation; null clears it. */
    public static boolean setGreeting(final String greeting) {
        final Feedback feedback = obtain("setGreeting");
        if (feedback == null) {
            return false;
        }
        try {
            feedback.setDefaultFeedbackGreeting(greeting);
            return true;
        } catch (final Throwable t) {
            logFailure("setGreeting", t);
            return false;
        }
    }

    /** Installs (or, with null, clears) the listener for new feedback messages. */
    public static boolean setListener(final FeedbackListener listener) {
        final Feedback feedback = obtain("setListener");
        if (feedback == null) {
            return false;
        }
        try {
            feedback.setOnNewFeedbackListener(listener);
            return true;
        } catch (final Throwable t) {
            logFailure("setListener", t);
            return false;
        }
    }
}
