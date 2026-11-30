#!/usr/bin/env bash
# Fetches the pinned Bugsee iOS xcframework into native/Bugsee.xcframework and verifies it.
#
#   scripts/fetch-native.sh                 download from the URL in native.json
#   scripts/fetch-native.sh --zip FILE      use a zip you already have (still verified)
#
# The zip is the SPM binaryTarget of github.com/bugsee/spm at the pinned tag. Its SHA-256 is pinned
# in native.json (and guarded against the real Package.swift by the binding tests). Nothing is
# unpacked until the checksum matches. Nothing downloaded is committed: native/ is git-ignored.
set -euo pipefail

here="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
native="$here/native"
manifest="$here/native.json"
versions_props="$here/../../build/Versions.props"

zip_override=""
while [ $# -gt 0 ]; do
  case "$1" in
    --zip) zip_override="${2:?--zip needs a file}"; shift 2 ;;
    -h|--help) sed -n '2,12p' "$0"; exit 0 ;;
    *) echo "unknown argument: $1" >&2; exit 2 ;;
  esac
done

json() { python3 -I -c 'import json,sys; print(json.load(open(sys.argv[1]))[sys.argv[2]])' "$manifest" "$1"; }

version="$(json sdkVersion)"
url="$(json zipUrl)"
want="$(json zipSha256)"

pinned="$(sed -n 's:.*<BugseeIosSdkVersion>\(.*\)</BugseeIosSdkVersion>.*:\1:p' "$versions_props")"
if [ "$pinned" != "$version" ]; then
  echo "native.json sdkVersion ($version) does not match build/Versions.props BugseeIosSdkVersion ($pinned)" >&2
  exit 1
fi

stamp="$native/.fetched-$want"
# A caller-supplied zip is always verified; the shortcut is only for the download path.
if [ -z "$zip_override" ] && [ -f "$stamp" ] && [ -d "$native/Bugsee.xcframework" ]; then
  echo "Bugsee.xcframework $version already present ($want)"
  exit 0
fi

work="$(mktemp -d "${TMPDIR:-/tmp}/bugsee-ios-fetch.XXXXXX")"
trap 'rm -rf "$work"' EXIT

if [ -n "$zip_override" ]; then
  cp "$zip_override" "$work/sdk.zip"
else
  curl --fail --location --silent --show-error --proto '=https' --tlsv1.2 --output "$work/sdk.zip" "$url"
fi

got="$(shasum -a 256 "$work/sdk.zip" | cut -d' ' -f1)"
if [ "$got" != "$want" ]; then
  echo "checksum mismatch for the Bugsee iOS zip: expected $want, got $got" >&2
  exit 1
fi

mkdir "$work/unpack"
unzip -q "$work/sdk.zip" -d "$work/unpack"
[ -d "$work/unpack/Bugsee.xcframework" ] || { echo "zip has no Bugsee.xcframework" >&2; exit 1; }

rm -rf "$native/Bugsee.xcframework"
mkdir -p "$native"
rm -f "$native"/.fetched-*
mv "$work/unpack/Bugsee.xcframework" "$native/Bugsee.xcframework"
touch "$stamp"
echo "Bugsee.xcframework $version fetched and verified ($want)"
