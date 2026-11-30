#!/usr/bin/env bash
# Source this: puts the .NET 8 SDK (needed for net8.0-android/ios) first on PATH.
# Install once:  dotnet-install.sh --channel 8.0 --install-dir "$HOME/.dotnet-8" --no-path
#                DOTNET_ROOT="$HOME/.dotnet-8" "$HOME/.dotnet-8/dotnet" workload install android ios
export DOTNET_ROOT="${BUGSEE_DOTNET8_ROOT:-$HOME/.dotnet-8}"
export PATH="$DOTNET_ROOT:$PATH"
export DOTNET_CLI_TELEMETRY_OPTOUT=1
