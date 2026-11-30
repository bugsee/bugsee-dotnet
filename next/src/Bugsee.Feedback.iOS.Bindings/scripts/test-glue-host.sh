#!/usr/bin/env bash
# Compiles glue/src/BGSNetFeedback.m against a STUB of the add-on and runs glue-host-tests/harness.m on the Mac.
# Executes the glue's own logic (main-thread hop, strong listener, forwarding). Not the real add-on, not a device test.
# Needs Xcode command line tools only (no fetched binary, no network).
set -euo pipefail
here="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
work="$(mktemp -d "${TMPDIR:-/tmp}/bugsee-ios-feedback-glue-host.XXXXXX")"
trap 'rm -rf "$work"' EXIT
xcrun clang -fobjc-arc -std=gnu11 -Wall -Wextra -Werror -Wno-unused-parameter -Wno-unused-function \
  -DBGS_NET_FEEDBACK_HOST_TEST=1 -I "$here/glue-host-tests/stub" -I "$here/glue/include" \
  "$here/glue/src/BGSNetFeedback.m" "$here/glue-host-tests/harness.m" \
  -framework Foundation -o "$work/harness"
"$work/harness"
