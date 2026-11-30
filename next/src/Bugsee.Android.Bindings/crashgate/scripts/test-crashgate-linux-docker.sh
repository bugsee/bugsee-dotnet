#!/usr/bin/env bash
# Runs the host harness inside a Linux container (this includes the raw rt_sigprocmask path, which does not exist on macOS).
# IMAGE must have gcc; default is the CI runner image found on the dev Mac. Read-only mount. Not a device run.
set -euo pipefail
here="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
image="${IMAGE:-bugsee/gh-actions-runner:2.337.0}"
docker run --rm --entrypoint bash -v "$here:/crashgate:ro" "$image" -c '
  set -e
  d=$(mktemp -d /tmp/crashgate.XXXXXX)
  gcc -std=gnu11 -O0 -g -D_GNU_SOURCE -Wall -Wextra -Werror /crashgate/native/bgcg_core.c /crashgate/native/tests/harness.c -o "$d/harness"
  "$d/harness" /crashgate/native/tests/predicate-vectors.txt
'
