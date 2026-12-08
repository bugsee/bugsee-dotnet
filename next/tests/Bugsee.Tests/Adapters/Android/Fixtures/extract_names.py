import os, re, subprocess, sys
USAGE = "usage: python3 extract_names.py <out-file> [<android-sdk-clone>]  (or set BUGSEE_ANDROID_SDK_CLONE)"
if len(sys.argv) < 2 or len(sys.argv) > 3:
    sys.exit(USAGE)
S = sys.argv[2] if len(sys.argv) == 3 else os.environ.get("BUGSEE_ANDROID_SDK_CLONE")
if not S or not os.path.isdir(S):
    sys.exit("error: Android SDK clone path missing or not a directory. " + USAGE)
B = "library/src/main/java/com/bugsee/library/"
def show(path):
    return subprocess.check_output(["git","-C",S,"show","v7.7.0:"+B+path]).decode()
def strip(src):
    src = re.sub(r"/\*.*?\*/", "", src, flags=re.S)
    return re.sub(r"//[^\n]*", "", src)
out = []
out.append("# Names and constants the Android adapter relies on, extracted by script from the pinned Android SDK (git tag v7.7.0).")
out.append("# Script: extract_names.py (this folder; python3 extract_names.py <out> [<sdk clone>] or env BUGSEE_ANDROID_SDK_CLONE). Never hand-edit; re-run it when the pin moves.")
def enum_members(src, name):
    m = re.search(r"enum\s+"+name+r"\b[^{]*\{", src)
    i = m.end(); depth = 0; cur = ""; parts = []
    while True:
        c = src[i]
        if c == "(": depth += 1
        elif c == ")": depth -= 1
        if depth == 0 and c in ";}":
            parts.append(cur); break
        if depth == 0 and c == ",":
            parts.append(cur); cur = ""
        else:
            cur += c
        i += 1
    members = []
    for part in parts:
        mm = re.match(r"\s*([A-Za-z_]\w*)\s*(?:\((.*)\))?\s*$", part, flags=re.S)
        if mm: members.append((mm.group(1), mm.group(2)))
    return members
s = strip(show("contracts/options/LogLevel.java"))
for n,_ in enum_members(s,"LogLevel"): out.append("LogLevel "+n)
s = strip(show("contracts/internal/LogSource.java"))
for n,_ in enum_members(s,"LogSource"): out.append("LogSource "+n)
s = strip(show("contracts/exchange/Breadcrumb.java"))
for n,_ in enum_members(s,"Level"): out.append("BreadcrumbLevel "+n)
s = strip(show("contracts/exchange/NetworkEvent.java"))
for n,v in enum_members(s,"NetworkEventStage"): out.append("NetworkEventStage %s=%s" % (n, v.strip('"')))
s = strip(show("contracts/internal/DataRequestTypes.java"))
out.append("DataRequestType VIEW_HIERARCHY=" + re.search(r'VIEW_HIERARCHY\s*=\s*"([^"]+)"', s).group(1))
out.append("DataRequestType VIEW_HIERARCHY_TIMEOUT_MS=" + re.search(r'VIEW_HIERARCHY_TIMEOUT_MS\s*=\s*(\d+)', s).group(1))
s = strip(show("shared/threading/BugseeHandlers.java"))
out.append("ReportThread REPORT_HANDLER_THREAD_NAME=" + re.search(r'REPORT_HANDLER_THREAD_NAME\s*=\s*"([^"]+)"', s).group(1))
s = strip(show("contracts/internal/BugseeWrapperChannel.java"))
for m in re.finditer(r"default\s+\w+\s+(\w+)\s*\(([^)]*)\)", s):
    params = m.group(2).strip()
    n = 0 if not params else len(params.split(","))
    out.append("ChannelMethod %s/%d" % (m.group(1), n))
out.append("ChannelConstant TIMESTAMP_NOW=" + re.search(r"TIMESTAMP_NOW\s*=\s*(-?\d+)L", s).group(1))
s = strip(show("contracts/lifecycle/BugseeStatus.java"))
for n,_ in enum_members(s,"BugseeStatus"): out.append("BugseeStatus "+n)
open(sys.argv[1],"w").write("\n".join(out)+"\n")
