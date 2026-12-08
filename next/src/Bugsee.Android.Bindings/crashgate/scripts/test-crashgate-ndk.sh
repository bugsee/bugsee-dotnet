#!/usr/bin/env bash
# Cross-compiles native/bgcg_core.c as a shared library for the four Android ABIs (compile and link only; nothing is run).
# Optional: NDK (default: newest under ~/Library/Android/sdk/ndk), API (default 26).
set -euo pipefail
here="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
ndk="${NDK:-$(ls -d "$HOME"/Library/Android/sdk/ndk/*/ | sort -V | tail -1)}"
api="${API:-26}"
bin="$(echo "${ndk%/}"/toolchains/llvm/prebuilt/*/bin)"
work="$(mktemp -d "${TMPDIR:-/tmp}/bugsee-crashgate-ndk.XXXXXX")"
trap 'rm -rf "$work"' EXIT
for triple in aarch64-linux-android armv7a-linux-androideabi x86_64-linux-android i686-linux-android; do
  "$bin/${triple}${api}-clang" -std=gnu11 -O2 -fPIC -shared -D_GNU_SOURCE -Wall -Wextra -Werror \
    "$here/native/bgcg_core.c" -o "$work/libbugseecrashgate-$triple.so"
  echo "OK $triple android$api ($(basename "${ndk%/}"))"
done
echo "ALL COMPILED"
