#!/usr/bin/env bash
# Compiles glue/src/BGSNetBridge.m against a STUB of the SDK and runs glue-host-tests/harness.m on the Mac.
# Executes the glue's own logic (once-guards, prefix strip, launch options, main-thread hop). It does not
# exercise the real SDK and is not a device test. Needs Xcode command line tools only (no fetched binary).
set -euo pipefail
here="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
work="$(mktemp -d "${TMPDIR:-/tmp}/bugsee-ios-glue-host.XXXXXX")"
trap 'rm -rf "$work"' EXIT
# The stub's header lives at <Bugsee/BugseeSPI.h>, so the glue compiles unmodified.
xcrun clang -fobjc-arc -std=gnu11 -Wall -Wextra -Werror -Wno-unused-parameter -Wno-unused-function \
  -I "$here/glue-host-tests/stub" -I "$here/glue/include" \
  "$here/glue/src/BGSNetBridge.m" "$here/glue-host-tests/harness.m" \
  -framework Foundation -o "$work/harness"
"$work/harness"
