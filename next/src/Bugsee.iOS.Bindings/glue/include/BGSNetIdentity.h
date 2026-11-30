// The ONE place the .NET wrapper's native identity is defined (workbook 2.4.3).
//
// Everything in the glue that needs the wrapper type or version reads these macros:
//   - the BGSBugseeWrapper registered with +[Bugsee setWrapper:] (wrapperType / wrapperVersion)
//   - the `wrapper_info` launch option (type / version)
// The managed side must not carry its own spelling: it reads +[BGSNetBridge wrapperType] and
// compares it with its own constant in a test (see docs/README.md).
//
// Two spellings, on purpose:
//   BGS_NET_WRAPPER_TYPE       "dotnet"  the type registered with setWrapper: (decided, lowercase).
//   BGS_NET_WRAPPER_INFO_TYPE  "DOTNET"  the `wrapper_info.type` launch option. The iOS SDK compares it
//                                        with isEqualToString: against exactly "DOTNET"
//                                        (BGSWrapperOptions.m), and keys its .NET crash-signal defaults
//                                        off it, not off setWrapper:. Lowercase would silently lose them.
#ifndef BGS_NET_IDENTITY_H
#define BGS_NET_IDENTITY_H

#define BGS_NET_WRAPPER_TYPE @"dotnet"
#define BGS_NET_WRAPPER_INFO_TYPE @"DOTNET"

// Placeholder until the next-generation managed package defines its version source. Override at
// build time with -DBGS_NET_WRAPPER_VERSION='@"x.y.z"' (scripts/build-glue.sh --wrapper-version).
#ifndef BGS_NET_WRAPPER_VERSION
#define BGS_NET_WRAPPER_VERSION @"0.0.0-next"
#endif

#endif /* BGS_NET_IDENTITY_H */
