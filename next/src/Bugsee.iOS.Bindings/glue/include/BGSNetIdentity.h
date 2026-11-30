// The ONE place the .NET wrapper's native identity is defined (workbook 2.4.3).
//
// Everything in the glue that needs the wrapper type or version reads these macros:
//   - the BGSBugseeWrapper registered with +[Bugsee setWrapper:] (wrapperType / wrapperVersion)
//   - the `wrapper_info` launch option (type / version)
// The managed side must not carry its own spelling: it reads +[BGSNetBridge wrapperType] and
// compares it with its own constant in a test (see docs/README.md).
//
// The type string is exactly what the iOS SDK's BGSWrapperOptions recognises ("DOTNET"): the SDK
// keys its .NET crash-signal defaults off `wrapper_info.type`, not off setWrapper:. Whether the
// backend wants the same string in sdk.wrapper.type is an OPEN question (ios-sync-report 6.1, 6.8).
#ifndef BGS_NET_IDENTITY_H
#define BGS_NET_IDENTITY_H

#define BGS_NET_WRAPPER_TYPE @"DOTNET"

// Placeholder until the next-generation managed package defines its version source. Override at
// build time with -DBGS_NET_WRAPPER_VERSION='@"x.y.z"' (scripts/build-glue.sh --wrapper-version).
#ifndef BGS_NET_WRAPPER_VERSION
#define BGS_NET_WRAPPER_VERSION @"0.0.0-next"
#endif

#endif /* BGS_NET_IDENTITY_H */
