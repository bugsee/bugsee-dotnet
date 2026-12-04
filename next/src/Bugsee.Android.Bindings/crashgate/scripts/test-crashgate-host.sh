#!/usr/bin/env bash
# Compiles native/bgcg_core.c with native/tests/harness.c on this host and runs it. The harness raises REAL signals in forked
# child processes (fake runtime handler recovers by moving the PC; fake SDK reports and dies). Host-only: it proves the gate's
# logic, not Mono, ART, debuggerd or a device. Needs only a C compiler (cc). Optional: CC, CFLAGS_EXTRA (for example -arch x86_64).
set -euo pipefail
here="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
work="$(mktemp -d "${TMPDIR:-/tmp}/bugsee-crashgate-host.XXXXXX")"
trap 'rm -rf "$work"' EXIT
${CC:-cc} -std=gnu11 -O0 -g -D_GNU_SOURCE -Wall -Wextra -Werror ${CFLAGS_EXTRA:-} \
  "$here/native/bgcg_core.c" "$here/native/tests/harness.c" -o "$work/harness"
${RUNNER:-} "$work/harness" "$here/native/tests/predicate-vectors.txt" 2>&1 || exit $?
