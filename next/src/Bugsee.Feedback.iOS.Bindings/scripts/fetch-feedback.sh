#!/usr/bin/env bash
# Fetches the pinned Bugsee Feedback add-on SOURCE into native/feedback-src and verifies it.
#
#   scripts/fetch-feedback.sh                    download the archive of the pinned commit (native.json)
#   scripts/fetch-feedback.sh --tarball FILE     use an archive you already have (still verified)
#
# Nothing is unpacked until the SHA-256 matches the pin in native.json. native/ is git-ignored: nothing downloaded is committed.
set -euo pipefail

here="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
native="$here/native"
manifest="$here/native.json"

tarball_override=""
while [ $# -gt 0 ]; do
  case "$1" in
    --tarball) tarball_override="${2:?--tarball needs a file}"; shift 2 ;;
    -h|--help) sed -n '2,9p' "$0"; exit 0 ;;
    *) echo "unknown argument: $1" >&2; exit 2 ;;
  esac
done

json() { python3 -I -c 'import json,sys; print(json.load(open(sys.argv[1]))[sys.argv[2]])' "$manifest" "$1"; }

url="$(json tarballUrl)"
want="$(json tarballSha256)"
stamp="$native/.fetched-feedback-$want"

if [ -z "$tarball_override" ] && [ -f "$stamp" ] && [ -d "$native/feedback-src/Sources" ]; then
  echo "Feedback source already present ($want)"
  exit 0
fi

work="$(mktemp -d "${TMPDIR:-/tmp}/bugsee-ios-feedback-fetch.XXXXXX")"
trap 'rm -rf "$work"' EXIT

if [ -n "$tarball_override" ]; then
  cp "$tarball_override" "$work/src.tar.gz"
else
  curl --fail --location --silent --show-error --proto '=https' --tlsv1.2 --output "$work/src.tar.gz" "$url"
fi

got="$(shasum -a 256 "$work/src.tar.gz" | cut -d' ' -f1)"
if [ "$got" != "$want" ]; then
  echo "checksum mismatch for the Feedback source archive: expected $want, got $got" >&2
  exit 1
fi

mkdir "$work/unpack"
tar -xzf "$work/src.tar.gz" -C "$work/unpack" --strip-components=1
[ -f "$work/unpack/Package.swift" ] && [ -d "$work/unpack/Sources/BugseeFeedback" ] || { echo "archive is not the Feedback package" >&2; exit 1; }

rm -rf "$native/feedback-src"
mkdir -p "$native"
rm -f "$native"/.fetched-feedback-*
mv "$work/unpack" "$native/feedback-src"
touch "$stamp"
echo "Feedback source fetched and verified ($want)"
