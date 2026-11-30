#!/usr/bin/env bash
# Builds the hand-written Objective-C glue (glue/) into native/BugseeGlue.xcframework:
# a static library for ios-arm64 and for the simulator (arm64 + x86_64). Needs Xcode, and the
# pinned Bugsee.xcframework (scripts/fetch-native.sh) for the SDK headers (BugseeSPI.h).
#
#   scripts/build-glue.sh
#   scripts/build-glue.sh --wrapper-version 1.2.3     override BGS_NET_WRAPPER_VERSION
set -euo pipefail

here="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
native="$here/native"
sdk="$native/Bugsee.xcframework"
min_ios="$(sed -n 's:.*<BugseeIosDeploymentTarget>\(.*\)</BugseeIosDeploymentTarget>.*:\1:p' "$here/../../build/Versions.props")"
extra=()
while [ $# -gt 0 ]; do
  case "$1" in
    --wrapper-version) extra+=("-DBGS_NET_WRAPPER_VERSION=@\"${2:?}\""); shift 2 ;;
    *) echo "unknown argument: $1" >&2; exit 2 ;;
  esac
done

[ -d "$sdk" ] || { echo "run scripts/fetch-native.sh first ($sdk missing)" >&2; exit 1; }
[ -n "$min_ios" ] || { echo "BugseeIosDeploymentTarget not found in Versions.props" >&2; exit 1; }

work="$(mktemp -d "${TMPDIR:-/tmp}/bugsee-ios-glue.XXXXXX")"
trap 'rm -rf "$work"' EXIT

# <sdk name> <xcframework slice> <clang target suffix> <archs...>
build_slice() {
  local name="$1" slice="$2" sdkname="$3" triple_suffix="$4"; shift 4
  local sdkpath; sdkpath="$(xcrun --sdk "$sdkname" --show-sdk-path)"
  local libs=()
  for arch in "$@"; do
    local obj="$work/$name-$arch.o" lib="$work/$name-$arch.a"
    # -F points at the slice that holds Bugsee.framework: <Bugsee/BugseeSPI.h> resolves to the
    # framework's own Headers (the SPI headers ship in the zip; see docs/README.md).
    xcrun --sdk "$sdkname" clang -c -fobjc-arc -fmodules -Wall -Wextra -Werror -Wno-unused-parameter \
      -std=gnu11 -O2 -g \
      -target "$arch-apple-ios$min_ios$triple_suffix" -isysroot "$sdkpath" \
      -F "$sdk/$slice" -I "$here/glue/include" \
      ${extra[@]+"${extra[@]}"} \
      "$here/glue/src/BGSNetBridge.m" -o "$obj"
    xcrun libtool -static -o "$lib" "$obj"
    libs+=("$lib")
  done
  mkdir -p "$work/$name"
  xcrun lipo -create "${libs[@]}" -output "$work/$name/libBugseeGlue.a"
}

build_slice device ios-arm64 iphoneos "" arm64
build_slice sim ios-arm64_x86_64-simulator iphonesimulator "-simulator" arm64 x86_64

mkdir -p "$work/headers"
cp "$here/glue/include/"*.h "$work/headers/"

rm -rf "$native/BugseeGlue.xcframework"
xcrun xcodebuild -create-xcframework \
  -library "$work/device/libBugseeGlue.a" -headers "$work/headers" \
  -library "$work/sim/libBugseeGlue.a" -headers "$work/headers" \
  -output "$native/BugseeGlue.xcframework"
echo "built $native/BugseeGlue.xcframework"
