#!/usr/bin/env bash
# Source this: puts the .NET 8 SDK (needed for net8.0-android/ios) first on PATH.
# Install once:  dotnet-install.sh --channel 8.0 --install-dir "$HOME/.dotnet-8" --no-path
#                DOTNET_ROOT="$HOME/.dotnet-8" "$HOME/.dotnet-8/dotnet" workload install android ios
export DOTNET_ROOT="${BUGSEE_DOTNET8_ROOT:-$HOME/.dotnet-8}"
export PATH="$DOTNET_ROOT:$PATH"
export DOTNET_CLI_TELEMETRY_OPTOUT=1

# The Android binding build needs a JDK 17 (CI: actions/setup-java java-version 17, keep in step) (the net8 Android tooling otherwise picks whatever it finds first,
# which was JDK 11 here). Respect an existing JAVA_HOME; on macOS fall back to the JDK 17 java_home finds.
if [ -z "${JAVA_HOME:-}" ] && [ -x /usr/libexec/java_home ]; then
  _bugsee_jdk17="$(/usr/libexec/java_home -v 17 2>/dev/null || true)"
  if [ -n "$_bugsee_jdk17" ]; then export JAVA_HOME="$_bugsee_jdk17"; fi
  unset _bugsee_jdk17
fi
