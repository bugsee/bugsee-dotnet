package fbharness;

import com.bugsee.dotnet.feedback.FeedbackAccess;
import com.bugsee.library.Bugsee;
import com.bugsee.library.contracts.extensions.Feedback;
import com.bugsee.library.contracts.feedback.FeedbackListener;
import com.bugsee.library.contracts.options.OptionsContainer;

import java.util.ArrayList;
import java.util.List;

/**
 * Runs the hand-written feedback access helper on a host JVM against the pinned core and feedback classes. It proves the
 * helper's own logic (never throws, reports availability, forwards each call once); not that the feedback UI works.
 * Prints one line per failed check, then "CHECKS n FAILED m".
 */
public final class FeedbackHarness {
    private static int checks;
    private static final List<String> failures = new ArrayList<>();

    private static void check(final boolean ok, final String what) {
        checks++;
        if (!ok) {
            failures.add(what);
        }
    }

    static final class Fake implements Feedback {
        final List<String> calls = new ArrayList<>();
        boolean throwEverything;

        private void record(final String call) {
            calls.add(call);
            if (throwEverything) {
                throw new IllegalStateException("SECRET-MESSAGE-VALUE");
            }
        }

        @Override
        public Class<? extends com.bugsee.library.contracts.extensions.Extension> getType() {
            return Feedback.class;
        }

        @Override
        public void launch(final OptionsContainer options) {
        }

        @Override
        public void stop() {
        }

        @Override
        public void showFeedbackActivity() {
            record("show");
        }

        @Override
        public void setDefaultFeedbackGreeting(final String greeting) {
            record("greeting:" + greeting);
        }

        @Override
        public void setOnNewFeedbackListener(final FeedbackListener listener) {
            record(listener == null ? "listener:null" : "listener:set");
        }
    }

    public static void main(final String[] args) {
        // nothing registered: every call is a quiet "no", never an exception
        check(!FeedbackAccess.isAvailable(), "not available without the extension");
        check(!FeedbackAccess.show(), "show without the extension is false");
        check(!FeedbackAccess.setGreeting("hi"), "greeting without the extension is false");
        check(!FeedbackAccess.setListener(null), "listener without the extension is false");

        final Fake fake = new Fake();
        Bugsee.registerExt(Feedback.class, fake);
        check(FeedbackAccess.isAvailable(), "available once the extension is registered");
        check(FeedbackAccess.show() && fake.calls.contains("show"), "show reaches the extension once");
        check(FeedbackAccess.setGreeting("hello") && fake.calls.contains("greeting:hello"), "greeting reaches the extension");
        check(FeedbackAccess.setGreeting(null) && fake.calls.contains("greeting:null"), "a null greeting clears it");
        check(FeedbackAccess.setListener(null) && fake.calls.contains("listener:null"), "a null listener clears it");
        check(fake.calls.size() == 4, "exactly one forward per call: " + fake.calls);

        // the extension throws: the helper reports false, never rethrows, and logs only the class name
        fake.throwEverything = true;
        check(!FeedbackAccess.show(), "a throwing extension is a false, not an exception");
        check(!FeedbackAccess.setGreeting("x"), "a throwing extension is a false (greeting)");
        boolean leaked = false;
        for (final String line : android.util.Log.LINES) {
            if (line.contains("SECRET-MESSAGE-VALUE")) {
                leaked = true;
            }
        }
        check(!leaked, "no exception message reaches a log line");
        check(!android.util.Log.LINES.isEmpty(), "the failure is logged by class name");

        for (final String f : failures) {
            System.out.println("FAIL " + f);
        }
        System.out.println("CHECKS " + checks + " FAILED " + failures.size());
        System.exit(failures.isEmpty() ? 0 : 1);
    }
}
