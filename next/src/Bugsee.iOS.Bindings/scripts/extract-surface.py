#!/usr/bin/env -S python3 -I
"""Extracts, from the pinned Bugsee iOS SDK, every enum value / option key / selector / lifecycle
name the binding relies on, so none of them is ever typed by hand (workbook 8.5, 9.6).

Inputs
  --headers DIR        the Headers directory of one slice of native/Bugsee.xcframework
  --source-repo DIR    (optional) a bugsee-cocoa clone; with --source-commit it is read with
                       `git show`, never checked out or modified. Needed only for what no public
                       header declares: option-key VALUES and the wrapper_info keys.
Outputs (default: write them next to native.json)
  native-surface.json            the fixture the binding tests compare against
  ApiDefinition.OptionKeys.cs    [Field] bindings for every exported BugseeOption* key
  LifecycleEvents.g.cs           the lifecycle event names, prefix stripped
  --headers-json                 print only the header-derived section to stdout (used by the
                                 freshness test; touches no file)
  --refresh-headers              rewrite the header-derived sections of native-surface.json and keep the
                                 source-derived ones (option-key values, wrapper_info): no clone needed

Usage: scripts/extract-surface.py --headers native/Bugsee.xcframework/ios-arm64/Bugsee.framework/Headers \
           --source-repo <bugsee-cocoa clone> --source-commit b65bdca0
"""
import argparse
import hashlib
import json
import os
import re
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)

# ObjC types the binding mentions. Anything not listed here is not bound (docs/binding-surface.md).
BOUND_TYPES = [
    "Bugsee", "BugseeNetworkEvent", "BugseeNetworkSanitizer", "BugseeLogEvent", "BugseeExtendedReport",
    "BugseeAttachment", "BGSBreadcrumb", "BGSEvent", "BGSBugseeExchangeFactory", "BGSWrapperChannel",
    "BGSReportContract", "BGSAttachmentContract", "BGSSpan", "BGSTransaction",
]
BOUND_ENUMS = ["BugseeSeverityLevel", "BugseeCrashSignals", "BugseeLogLevel", "BGSLogEventSource", "BugseeNetworkType", "BGSSpanStatus"]
HEADER_FILES = [
    "Bugsee.h", "BugseeSPI.h", "BugseeConstants.h", "BugseeLogger.h", "BugseeNetworkEvent.h",
    "BugseeLogEvent.h", "BugseeExchange.h", "BugseeExtendedReport.h", "BugseeAttachment.h", "BugseeOptions.h",
    "BGSSpan.h", "BGSTransaction.h", "BugseeTheme.h",
]


def read(path):
    with open(path, encoding="utf-8") as f:
        return f.read()


def strip_comments(text):
    text = re.sub(r"/\*.*?\*/", "", text, flags=re.S)
    return re.sub(r"//[^\n]*", "", text)


def strip_macros(text):
    # NS_SWIFT_NAME(...), NS_SWIFT_SENDABLE and friends carry no ABI information.
    text = re.sub(r"NS_SWIFT_NAME\([^)]*\)", "", text)
    return re.sub(r"\bNS_SWIFT_\w+\b|\bNS_UNAVAILABLE\b|\bNS_DESIGNATED_INITIALIZER\b", "", text)


# ---------------------------------------------------------------- enums
def parse_enums(text):
    enums = {}
    pat = re.compile(
        r"typedef\s+(?:enum\s*:\s*(?P<u1>\w+)|NS_ENUM\(\s*(?P<u2>\w+)\s*,\s*\w+\s*\)|NS_OPTIONS\(\s*(?P<u3>\w+)\s*,\s*\w+\s*\))"
        r"\s*\{(?P<body>.*?)\}\s*(?P<name>\w+)?\s*;", re.S)
    for m in pat.finditer(text):
        underlying = m.group("u1") or m.group("u2") or m.group("u3")
        name = m.group("name")
        if not name:
            nm = re.search(r"NS_(?:ENUM|OPTIONS)\(\s*\w+\s*,\s*(\w+)\s*\)", m.group(0))
            name = nm.group(1) if nm else None
        if not name:
            continue
        values, nxt = {}, 0
        body = strip_macros(m.group("body"))
        for item in [i.strip() for i in body.split(",") if i.strip()]:
            if "=" in item:
                member, expr = [p.strip() for p in item.split("=", 1)]
                value = eval_expr(expr, values)
            else:
                member, value = item, nxt
            values[member] = value
            nxt = value + 1
        enums[name] = {"underlying": underlying, "values": values}
    return enums


def eval_expr(expr, known):
    expr = expr.strip()
    for k in sorted(known, key=len, reverse=True):
        expr = re.sub(r"\b%s\b" % re.escape(k), str(known[k]), expr)
    if not re.fullmatch(r"[0-9xXa-fA-F\s|&<>()+\-~]*", expr):
        raise ValueError("cannot evaluate enum expression: %r" % expr)
    return int(eval(expr, {"__builtins__": {}}, {}))  # noqa: S307 - charset restricted above


# ---------------------------------------------------------------- selectors
def balanced_blocks(text, kind):
    """Yield (name, parents, body) for each @interface/@protocol ... @end block."""
    pat = re.compile(r"@%s\s+(\w+)\s*(?:<([^>]*)>)?([^;{]*?)(?=[\n{])" % kind)
    pos = 0
    while True:
        m = pat.search(text, pos)
        if not m:
            return
        end = text.find("@end", m.end())
        if end < 0:
            return
        header_rest = text[m.start():m.end()]
        # forward declarations "@protocol X;" and categories "@interface X (Cat)" are skipped
        decl = text[m.start():text.find("\n", m.start())]
        pos = end + 4
        if decl.rstrip().endswith(";") or re.search(r"@interface\s+\w+\s*\(", decl):
            continue
        parents = []
        if kind == "protocol" and m.group(2):
            parents = [p.strip() for p in m.group(2).split(",") if p.strip() and p.strip() != "NSObject"]
        yield m.group(1), parents, text[m.end():end]


def parse_selectors(body):
    out = {"class": set(), "instance": set()}
    # properties
    for m in re.finditer(r"@property\s*\(([^)]*)\)\s*([^;]+);", body):
        attrs = [a.strip() for a in m.group(1).split(",")]
        decl = m.group(2).strip()
        name = re.search(r"(\w+)\s*$", decl).group(1)
        getter = next((a.split("=")[1].strip() for a in attrs if a.startswith("getter")), name)
        setter = next((a.split("=")[1].strip() for a in attrs if a.startswith("setter")), None)
        scope = "class" if "class" in attrs else "instance"
        out[scope].add(getter)
        if "readonly" not in attrs:
            out[scope].add(setter or "set" + name[0].upper() + name[1:] + ":")
    # methods: +/- (type)name[:(type)arg ...] ;
    for m in re.finditer(r"^\s*([+-])\s*\(([^)]*(?:\([^)]*\)[^)]*)*)\)\s*([^;]+);", body, flags=re.M):
        scope = "class" if m.group(1) == "+" else "instance"
        rest = m.group(3)
        parts = re.findall(r"(\w+)\s*:\s*\(", rest)
        if parts:
            out[scope].add("".join(p + ":" for p in parts))
        else:
            out[scope].add(rest.split()[0])
    return out


def parse_types(texts):
    types = {}
    for text in texts:
        for kind in ("interface", "protocol"):
            for name, parents, body in balanced_blocks(text, kind):
                sel = parse_selectors(body)
                entry = types.setdefault(name, {"parents": [], "class": set(), "instance": set()})
                entry["parents"] = sorted(set(entry["parents"]) | set(parents))
                entry["class"] |= sel["class"]
                entry["instance"] |= sel["instance"]
    return types


def with_parents(types, name, seen=None):
    seen = seen or set()
    if name in seen or name not in types:
        return {"class": set(), "instance": set()}
    seen.add(name)
    merged = {"class": set(types[name]["class"]), "instance": set(types[name]["instance"])}
    for parent in types[name]["parents"]:
        p = with_parents(types, parent, seen)
        merged["class"] |= p["class"]
        merged["instance"] |= p["instance"]
    return merged


# ---------------------------------------------------------------- the rest
def option_key_names(options_h):
    return re.findall(r"FOUNDATION_EXPORT\s+NSString\s*\*const\s+_Nonnull\s+(BugseeOption\w+)\s*;", options_h)


def lifecycle_events(spi_h):
    found = dict(re.findall(r'static\s+NSString\s*\*\s*const\s+(BGSLifecycleEvent\w+)\s*=\s*@"([^"]+)"', spi_h))
    return found


def theme_section(theme_h):
    """The properties of BugseeTheme (the appearance object): name, type, readonly, deprecated. The glue reaches them by name
    (BGSNetBridge +setAppearanceValue:forName:), so the facade's name tables are extracted from here, never typed."""
    props = []
    for m in re.finditer(r"@property\s*\(([^)]*)\)\s*([^;]+);", theme_h):
        attrs = [a.strip() for a in m.group(1).split(",")]
        decl = m.group(2)
        # the declaration reads "<Type> *<name>" or "<Type> <name>", optionally followed by DEPRECATED_MSG_ATTRIBUTE(...)
        head = re.sub(r"DEPRECATED_MSG_ATTRIBUTE\s*\(.*\)", "", decl, flags=re.S).strip()
        pm = re.match(r"(?P<type>\w+)\s*\*?\s*(?P<name>\w+)$", head)
        if not pm:
            raise SystemExit("cannot parse BugseeTheme property: %r" % decl)
        props.append({
            "name": pm.group("name"), "type": pm.group("type"),
            "readonly": "readonly" in attrs, "deprecated": "DEPRECATED" in decl,
        })
    props.sort(key=lambda p: p["name"])
    return {"properties": props}


def header_section(headers_dir):
    raw = {f: read(os.path.join(headers_dir, f)) for f in HEADER_FILES}
    texts = {f: strip_macros(strip_comments(t)) for f, t in raw.items()}
    enums = {}
    for t in texts.values():
        enums.update(parse_enums(t))
    # BugseeTheme is read by theme_section (its properties carry DEPRECATED_MSG_ATTRIBUTE, which the selector parser does not model)
    types = parse_types([t for f, t in texts.items() if f != "BugseeTheme.h"])
    missing = [t for t in BOUND_TYPES if t not in types]
    if missing:
        raise SystemExit("types not found in headers: %s" % missing)
    missing_enums = [e for e in BOUND_ENUMS if e not in enums]
    if missing_enums:
        raise SystemExit("enums not found in headers: %s" % missing_enums)
    events = lifecycle_events(raw["BugseeSPI.h"])
    prefix = os.path.commonprefix(list(events.values()))
    theme = theme_section(strip_comments(raw["BugseeTheme.h"]))
    return {
        "theme": theme,
        "headers": {f: hashlib.sha256(raw[f].encode()).hexdigest() for f in sorted(raw)},
        "enums": {e: enums[e] for e in BOUND_ENUMS},
        "optionKeys": sorted(option_key_names(raw["BugseeOptions.h"])),
        "lifecycleEventPrefix": prefix,
        "lifecycleEvents": {k: v[len(prefix):] for k, v in sorted(events.items())},
        "selectors": {
            t: (lambda m: {"class": sorted(m["class"]), "instance": sorted(m["instance"])})(with_parents(types, t))
            for t in BOUND_TYPES
        },
    }


def git_show(repo, commit, path):
    return subprocess.run(["git", "-C", repo, "show", "%s:%s" % (commit, path)], check=True,
                          capture_output=True, text=True).stdout


def source_section(repo, commit, key_names):
    base = "BugseeDev/BugseeLib/BugseeLib/"
    options_m = git_show(repo, commit, base + "BugseeOptions.m")
    values = {}
    for name in key_names:
        m = re.search(r"NSString\s*\*const\s+%s\s*=\s*@\"([^\"]+)\"" % re.escape(name), options_m)
        if not m:
            raise SystemExit("no value for %s in BugseeOptions.m@%s" % (name, commit))
        values[name] = m.group(1)
    wrapper_m = git_show(repo, commit, base + "BGSWrapperOptions.m")
    dotnet = re.search(r'\[options\[@"type"\] isEqualToString:@"(DOTNET)"\]', wrapper_m)
    info_key = re.search(r'_options\[@"(wrapper_info)"\]', options_m)
    if not (dotnet and info_key):
        raise SystemExit("wrapper_info / DOTNET not found in the pinned source")
    members = {k: re.search(r'options\[@"%s"\]' % k, wrapper_m) is not None for k in ("type", "version", "build")}
    if not all(members.values()):
        raise SystemExit("wrapper_info members not all found: %s" % members)
    vh_m = git_show(repo, commit, base + "Capture/Providers/ViewHierarchy/BGSCaptureDataProviderViewHierarchy.m")
    budget = re.search(r"BGSManagedHierarchyTimeoutMs\s*=\s*(\d+)\s*;", vh_m)
    if not budget:
        raise SystemExit("BGSManagedHierarchyTimeoutMs not found in the pinned source")
    return {
        "sourceCommit": commit,
        # The SDK's own budget for a wrapper data request ("vh"); documentation only: the glue adds no timer of its own.
        "dataRequestTimeoutMs": int(budget.group(1)),
        "optionKeyValues": values,
        "wrapperInfo": {
            "key": info_key.group(1), "typeKey": "type", "versionKey": "version", "buildKey": "build",
            "dotnetType": dotnet.group(1),
            "source": "BGSWrapperOptions.m (+optionsFromDictionary:), BugseeOptions.m (-updateLaunchOptions:)",
        },
    }


def pascal(name, prefix):
    return name[len(prefix):] if name.startswith(prefix) else name


def option_keys_cs(keys):
    lines = [
        "// <auto-generated> scripts/extract-surface.py from the pinned SDK headers. Do not edit. </auto-generated>",
        "// One [Field] per exported BugseeOption* key. The VALUES are read from the native symbol at run time;",
        "// no option key string is typed anywhere in this repository except in native-surface.json.",
        "using Foundation;",
        "using ObjCRuntime;",
        "",
        "namespace BugseePlugin.Bindings.iOS;",
        "",
        "[Internal]",
        "[Static]",
        "[BaseType (typeof (NSObject))]",
        "interface BugseeOptionKeys",
        "{",
    ]
    for k in keys:
        lines += ['\t[Field ("%s", "__Internal")]' % k, "\tNSString %s { get; }" % pascal(k, "BugseeOption"), ""]
    lines += ["}", ""]
    return "\n".join(lines)


def lifecycle_cs(events, prefix):
    lines = [
        "// <auto-generated> scripts/extract-surface.py from BugseeSPI.h. Do not edit. </auto-generated>",
        "// Lifecycle event names as BGSNetBridge delivers them: the SDK's \"%s\" prefix already stripped." % prefix,
        "namespace BugseePlugin.Bindings.iOS;",
        "",
        "internal static class BugseeLifecycleEvents",
        "{",
        '\tpublic const string Prefix = "%s";' % prefix,
    ]
    for k, v in events.items():
        lines.append('\tpublic const string %s = "%s";' % (pascal(k, "BGSLifecycleEvent"), v))
    lines += ["}", ""]
    return "\n".join(lines)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--headers", required=True)
    ap.add_argument("--source-repo")
    ap.add_argument("--source-commit")
    ap.add_argument("--headers-json", action="store_true")
    ap.add_argument("--refresh-headers", action="store_true",
                    help="rewrite only the header-derived sections of native-surface.json (keeps the source-derived ones); needs no clone")
    args = ap.parse_args()

    section = header_section(args.headers)
    if args.headers_json:
        json.dump(section, sys.stdout, indent=2, sort_keys=True)
        sys.stdout.write("\n")
        return
    if args.refresh_headers:
        with open(os.path.join(ROOT, "native-surface.json")) as f:
            out = json.load(f)
        out.update(section)
    else:
        if not (args.source_repo and args.source_commit):
            raise SystemExit("--source-repo and --source-commit are required to write the fixture (or --refresh-headers)")
        with open(os.path.join(ROOT, "native.json")) as f:
            sdk = json.load(f)["sdkVersion"]
        out = {"_comment": "GENERATED by scripts/extract-surface.py. Do not edit by hand.", "sdkVersion": sdk}
        out.update(section)
        out.update(source_section(args.source_repo, args.source_commit, section["optionKeys"]))
    with open(os.path.join(ROOT, "native-surface.json"), "w") as f:
        json.dump(out, f, indent=2, sort_keys=True)
        f.write("\n")
    with open(os.path.join(ROOT, "ApiDefinition.OptionKeys.cs"), "w") as f:
        f.write(option_keys_cs(section["optionKeys"]))
    with open(os.path.join(ROOT, "LifecycleEvents.g.cs"), "w") as f:
        f.write(lifecycle_cs(section["lifecycleEvents"], section["lifecycleEventPrefix"]))
    print("wrote native-surface.json, ApiDefinition.OptionKeys.cs, LifecycleEvents.g.cs")


if __name__ == "__main__":
    main()
