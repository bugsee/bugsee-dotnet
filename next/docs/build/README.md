# Symbols, upload tool and project-file edits (workbook Parts 16 and 17), for .NET

Status: implemented and unit/integration tested on the host; **nothing here has been proven against a real Bugsee
endpoint, a real app token, a device, an emulator or a simulator** (see "What is not proven").

## What the workbook says, and what it leaves open

Part 16 is written from the React Native reference: a Gradle plugin does Android mapping and NDK symbols, an Xcode
scheme post-action does dSYMs, and a Node CLI (`bugsee-cli debug-files upload --type sourcemaps`) uploads. Part 17
describes editing a customer's build files and names "an MSBuild target" as one of the shapes. Read together with the
sync reports:

- Android: the Gradle plugin (4.1.x) is **not applicable** to a .NET app, which does not run Gradle for the app; the
  `ndk.enabled` symbol upload and the root `app_token=` properties file therefore have to be *reimplemented* as a build
  step (android-sync-report, Gradle plugin row). Plugin 4.1.0 registers symbol upload for release-like variants only; the
  default gating here follows that (below).
- iOS: the SDK zip ships `Tools/BugseeAgent` and `Tools/BugseeClean` for dSYM upload. How they are invoked is not
  written down anywhere we have (ios-sync-report 16.10: UNVERIFIED).
- **The wire contract is not in the workbook.** It names the CLI form (`debug-files upload --type T`), says the CLI adds
  the API version path itself, that an empty token stays unset, and that the only known `--type` is `sourcemaps`
  (which is for JavaScript, not .NET). It does not name the token or endpoint variables, the `--type` values for managed
  PDBs, dSYMs, R8 mappings or native symbols, nor an HTTP route or field names. **None of these are guessed**; they are
  explicit inputs that refuse the run when unset (open questions 1 to 3).

## The split (and why)

| Piece | Where | Why there |
|---|---|---|
| Discovery, planning, request construction, retry/failure policy, credential handling, the project-file editor | `src/Bugsee.Build` (library, namespaces `Safety`, `Discovery`, `Upload`, `Edit`, `Cli`) | Everything that has logic is plain .NET, tested without a build host and without a network. |
| MSBuild tasks (`BugseeUploadSymbols`, `BugseeFindSymbols`, `BugseeEditProjectFile`) | `src/Bugsee.Build/Tasks` | Thin adapters: map task parameters to the library and library log lines to MSBuild messages/warnings. Same assembly so the package ships one DLL with no dependencies next to it. |
| `.props` / `.targets` | `src/Bugsee.Build/build/Bugsee.Symbols.{props,targets}` | Defaults, the Release/Archive gate, and three explicit targets. |
| Standalone tool `bugsee-symbols` | `tools/Bugsee.SymbolTool` | Workbook 16.12/16.13: the uploader is a separate executable, not something the app loads. It is `Main` forwarding to `SymbolTool.Run`; parsing, exit codes and behaviour live in the library, where they are tested. |
| Tests | `tests/Bugsee.Build.Tests` | xunit, net8.0. Includes a real `dotnet build` of a fixture project importing the targets. |

The upload *transport* is an interface with two implementations: the **CLI** transport spawns the Bugsee upload CLI
(workbook 16.18 form; the default) and the **HTTP** transport sends multipart over an injectable `HttpMessageHandler`
(tests use a fake; it needs a caller-supplied contract and is the retry/failure-policy test vehicle, not a claim about
what the server accepts).

## Commands

```
bugsee-symbols discover --root DIR [--root DIR ...] [--file PATH ...] [--kind pdb|dsym|mapping|native ...] [--max-bytes N]
bugsee-symbols upload   --root DIR ... [--dry-run] [--endpoint URL] [--transport cli|http]
                        [--cli PATH --cli-token-env NAME --cli-endpoint-env NAME] [--type kind=cliType ...]
                        [--attempts N] [--timeout-seconds N] [--strict] [--allow-empty]
bugsee-symbols edit     --file PROJECT.csproj [--kinds pdb;dsym;mapping] [--disable] [--dry-run]
```

Default kinds are `pdb`, `dsym`, `mapping`. `native` (unstripped `.so`) is opt-in because NDK symbol upload is "not yet
wired" in the reference (16.20) and nobody has shown a native frame symbolicated from it.

Exit codes (`ToolExit`): 0 ok (including dry run and a deliberate skip), 1 usage, 2 refused before sending (bad
endpoint, guard, unspecified contract, `--strict` with no token), 3 nothing found, 4 an upload failed, 5 token rejected,
6 retries exhausted, 7 file problem (a file that was dropped: too large, stale PDB, unreadable, or an explicitly named file that is unusable; set even when other files uploaded, and a dropped file is logged as a warning), 8 time budget spent.

## What gets uploaded, and what never does

Discovery only ever looks under the roots (and explicit files) the caller named.

| Kind | Found as | Debug id | Refused / skipped when |
|---|---|---|---|
| `pdb` | `*.dll`/`*.exe` with a sibling `*.pdb` | the portable-PDB GUID | **the PDB does not carry the assembly's debug id** (stale: 16.7, 16.18); Windows (non-portable) PDB; embedded PDB (no file); no PDB; no debug directory |
| `dsym` | `*.dSYM` directory with `Contents/Resources/DWARF/*` | Mach-O `LC_UUID` per slice (thin or fat) | no DWARF content |
| `mapping` | file named `mapping.txt` that reads as R8/ProGuard | `pg_map_id` if present | does not look like a mapping |
| `native` | `*.so` (ELF, little endian) | GNU build id | **pre-stripped** (no `.symtab` and no `.debug_info`: 16.6, never claimed symbolicated) |

Safety limits: directory links are never followed; every link is resolved (realpath: file links AND directory links at any path component) and a candidate whose real path is outside its root is skipped; size and the de-duplication key come from the resolved target, never the link; `..` in a root
does not widen the search (the root is canonicalised first); depth 8, 50 000 entries per root (the files inside a dSYM's `DWARF` directory count too; a bundle that does not fit truncates the root and is not published half measured), 200 files per run, and a
512 MiB per-file cap (**our own safety cap, not a server limit**: the workbook states none). Directory items (dSYM) cannot be
sent by the HTTP transport (no archive format is specified): they come back as "contract open", not improvised.

`obj/` roots produce a warning: what the program loads may be a later copy (16.7). The PE-to-PDB id equality is only the
local half of 16.8: it proves the pair is consistent, not that the runtime loaded this assembly or that the dashboard
symbolicates.

## Credentials and logs (workbook 1.6, 10.6, 16.9, 16.11, 16.18)

- The token is read from the environment only (`BUGSEE_APP_TOKEN`, a proposal, see open question 2). `--token`,
  `--app-token` and `--secret` are refused and not echoed: a command line is visible to every process and printed by
  build logs. The MSBuild tasks have **no** token parameter (parameters are recorded by binary logs); only the *name*
  of the variable is a parameter. A test fails if a token-like parameter appears.
- A missing or empty token (an empty variable stays unset) is a quiet skip with one line and exit 0, decided BEFORE
  discovery and before the endpoint is judged: no files are looked at, so a developer machine that never uploads sees
  no discovery warning ("no symbol files", stale PDB) either (16.18). Tested at the service level and in a real build with
  `DebugType=embedded` and `MSBuildTreatWarningsAsErrors`. A dry run still discovers (it needs no token).
- A placeholder-looking token is never sent to a live endpoint; to a dead endpoint (loopback, `localhost`, `.invalid`) it
  is allowed, which is the CI shape in 10.6.3.
- The endpoint must be the host without an API version (a trailing `/v2` is refused), without credentials, query or
  fragment, and http only for a dead endpoint.
- The credential is a `Secret` whose `ToString()` is `[secret]`, and every log goes through a `RedactingLog` as a last line
  of defence. Messages are composed from fixed vocabulary plus file *leaf names*; exceptions are reduced to their class name
  (`SafeText.Describe`); a response body is never read; the child CLI's output is discarded. A source scanner test
  (`SourceScanTests`) fails on `.Message`, `LogErrorFromException`, an exception in a string or a sink, and on any `http(s)://`
  literal or real host in the shipped sources.
- The HTTP handler the tool builds does not follow redirects (a custom credential header is not stripped on redirect).
- Workbook 10.6.3a: with `BUGSEE_TOOL_DEAD_ENDPOINT_ONLY=1` the CLI and the task refuse any send or spawn whose endpoint is
  missing or not dead, and `GuardedProcessRunner` refuses at the spawn point. Every test that could spawn uses it.
- **Known limitation we cannot fix here:** MSBuild itself prints environment variables at `-v:diag` and stores them in a
  binary log, so a token supplied through the environment can appear there. The tasks never put it anywhere else; CI should
  not run diagnostic logging or publish binlogs with the upload token present (open question 11).

## Failure and retry policy

Retried (up to 3 attempts, exponential backoff 1 s, 2 s, ... capped at 30 s with 20% jitter, `Retry-After` honoured but
capped): network faults, per-attempt timeouts (120 s), HTTP 408, 429, 500, 502, 503, 504. Final at once: 401/403 (and the
remaining files are **not** attempted, so a rejected token is not hammered), 413, other 4xx, redirects. One overall budget
(300 s, 16.18's number) ends the run. The CLI transport treats any non-zero exit as final: its exit-code taxonomy is
unknown, so it is not guessed (open question 8).

The MSBuild task **never fails a build unless `BugseeSymbolUploadFailOnError=true`** (16.18): a failed upload, a refusal
and an unexpected exception are never errors; a refusal or exception (`BSYMR`) is a low-importance message, except a
missing upload type for a kind that was found, which is a `BSYMW` line (normal importance; a warning with `FailOnError`;
in a detached upload it is in the upload's log, whose path the build log prints) (so `-warnaserror` is unaffected; visible at `-v:d`), and every other task message (`BSYMW`: a failed launch, a per-file upload failure, no symbol files found, a discovery problem) and a skip is a normal-importance message, so none of them can trip `-warnaserror`; with `FailOnError` the `BSYMW` messages are real warnings. With `FailOnError` a failed upload logs `BSYME` with the outcome name before the task fails. On Windows the upload CLI is resolved through PATH/PATHEXT; a `.cmd`/`.bat` (npm style) runs through `cmd.exe /c` with every argument quoted, and an argument containing a quote, `%` or a line break is refused rather than passed.

## MSBuild integration

Package layout the orchestrator must ship: `build/Bugsee.Symbols.props`, `build/Bugsee.Symbols.targets` (imported by
the Bugsee package's own props/targets) and `tasks/net8.0/Bugsee.Build.dll` (+ pdb). `BugseeBuildTaskAssembly` overrides the
task path (the tests do).

| Property | Default | Meaning |
|---|---|---|
| `BugseeUploadSymbols` | `true` | master switch; with no token it only logs the skip line |
| `BugseeSymbolKinds` | `pdb;dsym;mapping` | add `native` to opt in |
| `BugseeSymbolRoots` | `$(OutDir)` | `;`-separated roots to search. The default includes the copy-local PDBs of referenced projects (crash stacks run through them). Every project that imports the targets uploads, except test projects (`IsTestProject=true`), which never do: in a solution where a library and the app both reference the package, set `BugseeUploadSymbols=false` in the library so its PDBs are sent once, with the app |
| `BugseeSymbolUploadInDebug` | `false` | Debug builds do not upload (16.10); gate is Release or `ArchiveOnBuild=true` |
| `BugseeSymbolUploadDryRun` | `false` | plan only, nothing sent, no token or endpoint needed |
| `BugseeSymbolUploadWait` | `false` | `false`: the upload is a detached `bugsee-symbols upload` process, the build does not wait (16.12); `true`: wait, bounded by the timeout |
| `BugseeSymbolsTool` | `bugsee-symbols` | the standalone tool a detached upload starts (name on PATH or absolute path); unverified packaging |
| `BugseeSymbolUploadLog` | `$(IntermediateOutputPath)bugsee-symbols-upload.log` | where the detached upload writes its log (`--log-file`); the build log only says it started. Where no path is configured, or the configured directory cannot be created, the log goes in a freshly created private directory `bugsee-symbols-<random>/` under the temp folder (never a fixed name in it); the build log prints the path. The file is opened exclusively (so read it after the run ends); if another upload still holds it, a sibling `bugsee-symbols-upload.<pid>.log` is used. The task applies these rules itself before it starts the upload and passes the result, so the path the build log prints is the file the upload writes (only two launches racing for the same path within the moment between that check and the child opening the file can still move the second to a sibling) |
| `BugseeSymbolUploadFailOnError` | `false` | see above; `true` also waits, since a failure can only fail the build if the build has the result |
| `BugseeSymbolUploadTimeoutSeconds` | `300` | overall budget |
| `BugseeTokenVariable` | `BUGSEE_APP_TOKEN` | **name** of the variable holding the token |
| `BugseeEndpoint` | empty | else `BUGSEE_ENDPOINT`; host only, no version |
| `BugseeUploadCli` | `bugsee-cli` | prefer an absolute path: Xcode's `PATH` is `/usr/bin:/bin:/usr/sbin:/sbin` (16.14) |
| `BugseeUploadCliTokenVariable`, `BugseeUploadCliEndpointVariable` | empty | what the CLI reads: unspecified, so unset refuses |
| `@(BugseeSymbolUploadType)` | none | items named by kind with `Type` metadata, the CLI `--type` value; only kinds whose files were actually found need one (checked after discovery, the same in the waiting and the detached path) |

Targets: `BugseeSymbols_Upload` (after `Build`, gated), `BugseeSymbols_Find` (on demand, no network), and
`BugseeSymbols_AddBlock` / `BugseeSymbols_RemoveBlock` (project-file edits, **only ever run on purpose**; a normal build never edits
a file, and a test proves it). They only add or remove the marked block; to turn uploads off set `BugseeUploadSymbols=false`.

Multi-targeting (`<TargetFrameworks>`, e.g. `net8.0-android;net8.0-ios`): `dotnet build` runs `Build` once in the
cross-targeting outer build and once per TFM. `BugseeSymbols_Upload` (and the non-Core skip line) run only in the inner,
per-TFM builds (`'$(IsCrossTargetingBuild)' != 'true'`): one upload (one detached process) per TFM, rooted at that TFM's
`$(OutDir)`, and none from the outer build, whose `$(OutDir)` is the parent of every TFM's output. An integration test
builds a two-TFM project and asserts exactly that. The on-demand targets are not guarded: `BugseeSymbols_AddBlock` /
`RemoveBlock` run against the outer project edit the project file once; `BugseeSymbols_Find` run there lists every TFM's
output (pass `-p:TargetFramework=<tfm>` to list one).

## The project-file editor (Part 17)

For a .NET app the only customer file the wrapper has any reason to edit is the project file: a marked block that sets
the symbol properties. (No Gradle or Podfile edits are needed: the bindings carry the native dependencies, and the
Gradle plugin does not apply. If a Gradle host project is ever generated, a Gradle lexer would be needed; none is provided.)

```xml
  <!-- bugsee:begin symbols v1 -->
  <PropertyGroup>
    <BugseeUploadSymbols>true</BugseeUploadSymbols>
    <BugseeSymbolKinds>pdb;mapping</BugseeSymbolKinds>
  </PropertyGroup>
  <!-- bugsee:end symbols -->
```

| Rule | Where it is enforced |
|---|---|
| 17.1 Insert only at a canonical anchor, otherwise refuse | the anchor is the root closer: exactly one, depth zero, alone on its own line, root named `Project`; Allman-style (`</Project` then `>`), a closer sharing its line, duplicates, wrong root, DTD subsets, anything the lexer cannot read all refuse |
| 17.2 An anchor that ends inside a comment | one lexer (`XmlLineScanner`) knows comments, CDATA, processing instructions, declarations, quoted attribute values and the three line terminators, and records the state each line **starts** in; insertion is before the closer, never after an open construct |
| 17.3 Top-level block once | the block goes in once at depth one, before the closer; a second apply is a no-op |
| 17.4 Recognise your own lines by marker, never shape | markers must begin a line in ordinary content; the body must equal what we would render, byte for byte (indent, terminators, values), or apply and remove both refuse; a stray marker loses only its own marker line |
| 17.5 Never touch the customer's own equivalent | an existing `BugseeUploadSymbols` / `BugseeSymbolKinds` outside our block (case-insensitively, like MSBuild) means unchanged; remove never touches it; a commented-out one is not a declaration |
| 17.6 Idempotent and reversible | second apply writes nothing; changed options rewrite the block **in place** (stale pins); apply then remove restores the file byte for byte (BOM, CRLF/LF/CR, tabs, no final newline, mixed endings) |
| 17.7 Never throw a raw error | refusals are statuses with a message naming the file and what to do by hand; no value from the file is echoed; the task turns a refusal into a build error with that message |
| 17.8 Corpus, exact oracle | `SymbolsRecipeTests`: 4 templates x 18 hostile variants x 6 shapes = 432 generated inputs plus hand-written ones; the oracle is exact ordered line survival (output equals input with one contiguous run of our block inserted), not "contains"; every accepted input also round-trips and is idempotent |
| 17.9 Locale-insensitive | ordinal comparisons throughout; a test runs under `tr-TR` after asserting the runtime really has the Turkish rules |

Writing is conservative: only `.csproj`/`.props`/`.targets`; never a symlink, never read-only, UTF-8 only (BOM kept), no NUL; a
temp file next to the original (created owner-only), swapped in only if the original is still byte-for-byte what was read
just before the rename (an edit saved while the tool works is detected and nothing is written; a save landing in the instant
between that last check and the rename cannot be detected, because no platform offers a compare-and-rename for arbitrary
editors), Unix mode kept; `--dry-run` prints the exact `+`/`-` lines and writes nothing. The recipe has **no free-text
field** (kinds come from a closed vocabulary), so a token cannot be written through it; as a second check an edit whose added
lines contain the credential the process holds is refused.

## Open questions (not guessed)

1. **`--type` values** for managed PDB, dSYM, R8 mapping, native symbols. Only `sourcemaps` is known. Until set (`--type`
   / `@(BugseeSymbolUploadType)`), the CLI transport refuses.
2. **Variable names**: the tool's own proposals are `BUGSEE_APP_TOKEN`, `BUGSEE_ENDPOINT`; the names the CLI itself reads
   (16.11 says only "the token variable") are unset by default and required.
3. **The HTTP wire contract** (route, file field, credential header, type/debug-id fields) is unspecified; the HTTP transport
   requires all of it from the caller and is not wired into the MSBuild task.
4. **Debug id for .NET**: we use the portable-PDB GUID. Whether the backend keys managed symbols on that, with or without
   the stamp, and what the .NET runtime puts in the report (11.2), is for the wrapper and backend teams to confirm.
5. **dSYM upload**: is it `Tools/BugseeAgent` (arguments unknown), or an archive of the bundle? Not driven.
6. **Where .NET Android and iOS builds leave the R8 mapping and the dSYM**: default roots are only `$(OutDir)`; set
   `BugseeSymbolRoots` otherwise. Unverified (no device build was run).
7. **Server-side size limit** (ours is a local 512 MiB cap).
8. **The CLI's exit-code taxonomy** (so transient and permanent failures could be told apart).
9. **Visual Studio on Windows** builds .NET Android/iOS with .NET Framework MSBuild, which cannot load a `net8.0` task
   assembly. The repo rule is net8.0 only, so the task DLL is `net8.0`: it works with `dotnet build`/`dotnet msbuild`, **not**
   in VS's own build; the targets are guarded with `MSBuildRuntimeType == 'Core'` and `MSBuildVersion >= 17.8` (the .NET 8 SDK; the .NET 6/7 SDKs are Core MSBuild but cannot load a `net8.0` assembly), and a VS build or an older SDK logs one skip message instead of failing with MSB4062. A `netstandard2.0` task assembly (a deviation from the rule) is needed for VS; decision for the
   orchestrator.
10. **Target placement**: `AfterTargets="Build"` is proven on a plain console project only; the right hook for the Android
    package/aab and the iOS dSYM generation is unverified.
11. **Binlog/diag logs and the environment** (above).
12. 16.12 is followed by default: the task starts `bugsee-symbols upload --log-file ...` detached (token only in the child's
    environment, never an argument) and returns; the build log says only that it started and where the log is. The
    synchronous path (`BugseeSymbolUploadWait=true`, or `FailOnError=true`) is the opt-in. **Unproven**: that a child
    survives its MSBuild node on Windows (job objects) and in CI runners that kill the process group; that the tool is
    resolvable from the package layout (not decided; `BugseeSymbolsTool` is the seam). A failed launch is reported once (a message, or a warning with `FailOnError`).
13. **Trimming / AOT / assembly stores**: the PDB beside the output may not belong to the assembly the app actually loads
    (16.7). A device proof that "every debug id in the report equals the id of the file we upload" (16.8) is needed.

## What is proven, and what is not

Proven on the host (macOS, .NET 8.0.428): all tests pass (see tests/Bugsee.Build.Tests for the current count), including 432 generated corpus inputs, a real `dotnet msbuild`
of a fixture project that imports the targets (task loading, parameter binding, item flow, the Release/Debug gate, the skip
line, warn-versus-fail, no edit during a normal build, enable/disable round trip), a real portable PDB paired with its
assembly, a stale PDB rejected, synthetic Mach-O (thin and fat) and ELF files, the real process runner against `dotnet`.
Mutation check: 46 mutants (one per guard: PDB id halves, endpoint/token policy, placeholder rule, retry/auth/redirect, redaction, spawn guard, symlink/root containment, stripped native, anchor/marker/exact-body/customer-property rules, no-clobber/dry-run/symlink/read-only/secret guard, locale, token parameter, warn-only, Release gate, FailOnError default, CLI form, exit order). 44 were killed. 2 survive and are equivalent: requiring exactly one depth-zero closer (a well-formed document cannot have two, the lexer already refuses it) and BOM detection (the BOM character then round-trips as text). The script lives in the session scratchpad and is not shipped.

**Not proven:** any real upload; that a real Bugsee backend accepts what we send (the contract is open); embedded-PDB
assemblies (no fixture was built); a Windows PDB; Android and iOS builds, device runs, dashboard symbolication (16.8's second
half); a real unstripped NDK library; dSYMs produced by a real iOS build; Visual Studio; the `.targets` on Windows paths.
