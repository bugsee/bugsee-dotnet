# Channel, identity, lifecycle: managed core and the contract for platform adapters

Pure C#, no Android/iOS APIs. Namespaces `BugseePlugin.Internal.Channel`, `.Identity`, `.Lifecycle`, all `internal`.
The platform adapters (built elsewhere) implement `IWrapperChannel`, call `LifecycleDispatcher.OnLifecycleEvent`
from the native `onLifecycleEvent`, and read `IdentityHolder.Current` from the native identity getters.

Sources: workbook Parts 2 to 5 (snapshot 2026-11-30) corrected by the sync reports (Android 7.7.0, iOS 7.2.0).
The sync report wins where they disagree.

## What is here

| Piece | Job | Workbook |
|---|---|---|
| `IWrapperChannel`, `ChannelCapabilities`, `ChannelPlatformFacts` | What an adapter implements; capability probe for "older SDK lacks timestamped log / `currentTimeMillis`"; per-platform facts (iOS holds network until Launched, iOS native network factory returns nil) | 5.2.8, 5.3.1, 5.3.3 |
| `ChannelHolder` | Latest channel (always replaces), registration scope so nothing is sent from inside `setWrapper`, the single submission gate with a pre-launch buffer (keep with the production stamp) and a user-stop window in which items are discarded (`ProductionGate`), backlog drained off producer and lifecycle threads via `IBacklogScheduler`, no lock held while the native channel runs | 5.1, 5.1.1, 5.1.4, 5.2.7, 5.4.1 |
| `LogSubmitter` | `Custom` default source, accepted sources, SDK-clock stamping, `-1` when unknown, four-argument fallback | 5.2 |
| `BreadcrumbLevelTable`, `BreadcrumbSubmitter` | Name-based level mapping, requiresFiltering rules, per-platform timestamp rules | 5.3.5, 5.3.6 |
| `NetworkSubmitter` | Always `requiresFiltering = true`, iOS hold-until-Launched | 5.3.2, 5.3.3 |
| `FilterPipeline`, `FilterDeadlinePolicy`, `DeadlineGate`, `SdkFilterRequests` | Managed filter before submit, fail closed, never blocks, deadlines with injectable `IScheduler`; bookkeeping for filters the SDK asks the wrapper about | 5.4, 5.5.5 to 5.5.7 |
| `ConsoleEchoTable` | One-time console echo drop with caps that fail toward a second filter call | 5.5.1 to 5.5.3, 5.6.5 |
| `WrapperIdentity`, `IdentityHolder` | type/version/build/context, `unknown` never empty, string-only context, refinement replaces | Part 3, 2.4 |
| `LifecycleDispatcher`, `LifecycleEvent`, `LifecycleEventNames` | Prefix stripped once, unknown names forwarded, four status transitions only, report-id events | Part 4 |

## Policies chosen (change them in one place)

- **Pre-launch items:** items produced before the first launch (status `NotLaunched` or `Launching`, or any time the SDK
  cannot take them yet) are KEPT (cap 1000 per kind, oldest dropped first) and submitted when the SDK accepts them,
  carrying the stamp taken when they were PRODUCED. If an SDK clock was readable then (a channel with `CurrentTimeMillis`
  existed) the stamp is on the SDK clock. If not (early host console output before `setWrapper` delivered a channel), the
  item carries a managed monotonic reading (`IClock`) and is converted at SEND time as `sdkNow - (managedNow - producedAt)`
  (`SdkClock.ConvertAtSend`), so the backlog keeps its spread instead of landing at one instant, and no offset is stored
  that a device-clock change could stale. Only when the SDK has no clock at all (channel without `CurrentTimeMillis`)
  does a log go with -1 (TIMESTAMP_NOW) and a breadcrumb with 0 ("SDK stamps"); never a made-up time. Network events carry
  no stamp here and are the exception to "submit on Launching": iOS holds them until `Launched`.
- **Stop discards (product decision, supersedes the old "items produced after a Stop are queued"):** after a USER-initiated
  `Stop` nothing the app records is kept for a later launch or uploaded. `ProductionGate` is the window: `Begin()` when a
  stop actually stops a running/starting SDK (`LifecycleController.StopAsync`, even if the native stop later fails or hits
  its deadline), `End()` when the next launch is accepted. While open, `ChannelHolder.Submit` DISCARDS (counted in
  `DiscardedAfterStopCount`, nothing queued), and when it opens whatever the holder still queues is DROPPED (the native stop
  ends the session those items belong to; flushing them would put them in the next one). A stop with nothing to stop
  (never launched, already stopped) and a stop the SDK did by itself (a native `Stopped` event with no user stop) do NOT open
  it: those keep the old queue-and-flush behaviour, bounded by the cap. The check and the enqueue happen under the holder's
  lock and the drop takes the same lock after the flag was published, so a produce racing a Stop either is discarded or is
  cleared by the drop. Overflow beyond 1000 per kind drops the oldest.
- **Backlog draining:** never on a producer or lifecycle thread. `Submit`, `SetStatus`, `Flush` and registration
  dispose only ask the `IBacklogScheduler` (thread pool in production) for a drain job. At most one job exists at a
  time (per-kind FIFO), each sends a bounded slice (32 items) and reschedules itself while eligible work remains,
  and no lock is held while sending. A failed send drops only that item.
- **Filtering:** the managed filter runs in C# first and the submit passes `requiresFiltering = true`, so the
  embedder's native filter still runs. `BreadcrumbSdkFiltering.Skip` exists but is not the default and degrades to
  the filtering form on an SDK that cannot honour `false`. Nothing can submit a network event with `false`.
- **Deadlines:** `FilterDeadlinePolicy`: 9 s (strictly under the SDK's 10 s) for log and network on both platforms
  and for iOS breadcrumbs (iOS 7.1.0 and later drop at 10 s and ignores late replies); no timer for Android breadcrumbs.
  A reply that loses to the deadline is ignored and never written.
- **Type string:** `WrapperIdentity.TypeString = "DOTNET"` is the working value. The backend-agreed spelling is an
  OPEN question. The native copies must be compared with `WrapperIdentity.IsSameTypeSpelling` in a test.
- **Breadcrumb level numbers** in `BreadcrumbLevelTable` are test-fixture values, not extracted from the SDKs yet.

## Ordering contract (workbook 5.6): what adapters must honour

The trap: a bridge that runs "void" calls on a queue and "value-returning" calls inline lets a later returning call
overtake an earlier void one. In .NET this happens whenever an adapter posts a call (`SynchronizationContext.Post`,
`Task.Run`, `dispatch_async`, `Handler.post`, a `Channel<T>` consumer) instead of making it inline. A native lock does
not fix it: it serialises, it does not order.

### Setters another call reads: MUST be synchronous, inline on the caller's thread, in program order

Never post, never return a `Task` the caller may not await before the next line, never hop queues.

1. **Filter install / clear / enable** for logs, network events and breadcrumbs (`SetFilter` on the three submitters, and
   whatever native `setLogFilterEnabled` / `setNetworkFilterEnabled` equivalent the adapter exposes). The next produced
   line must see the new filter. A queued install lets the line through unfiltered (5.5.4: subscribe the managed
   listener first, then turn the native filter on; leave the subscription when the callback is cleared).
2. **Console echo note** (`ConsoleEchoTable.NoteForwarded`). It must land before the forward that causes the echo,
   or the native reader sees the line first and the filter runs twice.
3. **Channel registration and identity refinement** (`setWrapper`, `ChannelHolder.EnterRegistration`, `IdentityHolder.Replace`):
   one thread, or behind one lock (5.1.2). `OnChannelAvailable` itself only stores the channel and returns (no lock,
   no sends); everything buffered is flushed when the registration scope is disposed.
4. **Status seeding** (`ChannelHolder.SetStatus`) when the managed layer started after the SDK launched.
5. **Main-thread setters** that a later returning call reads (appearance, span and transaction setters, owned by other
   tasks) return a value and hop with a synchronous main-thread dispatch on the runtime thread (2.5.1, 5.6.2a).
   Do not queue them. (Never hop synchronously from the main thread to itself: run inline.)

### Fire-and-forget: MAY be queued or asynchronous

- `LogSubmitter.Log`, `NetworkSubmitter.Add`, `BreadcrumbSubmitter.Add`: they are write-only into the SDK. An item that
  is deliverable now (channel present, registration closed, status accepting, no older backlog of its kind) is sent
  inline on the producer's thread with no lock held, so program order holds per thread and its native filter runs on
  the caller. Every other item is queued (cap per kind, FIFO per kind) and is sent ONLY by a single drain job on
  `IBacklogScheduler` (the thread pool in production), in bounded slices that reschedule themselves, with no lock
  held while sending. The native filter of a backlog item therefore runs on a pool thread, never on the producer or
  on the native lifecycle thread. Status change, registration dispose and `Submit` only request that job. They must NOT be hopped to another thread by the adapter
  (2.5.2: their filter runs on the calling thread, and a hop eats the deadline); "may be fire-and-forget" means
  the caller does not need a result, not that the adapter should post them. Calling them inline is the default.
- Delivery of lifecycle events to managed subscribers (they arrive off the main thread from native already).
- `IWrapperChannel.OnWrapperReady` (idempotent natively; call it after registration returned).
- Report-handler completion and `requestData` replies must not be queued behind UI work either (2.5.2, 8.1), but
  they belong to other tasks.

### Always

- Never call the channel while holding a lock a filter might need (5.4.1). The holder holds none while sending.
- Never block the calling thread waiting for a filter decision (5.4.1). `FilterPipeline` returns as soon as the
  filter returned; the decision may arrive later from any thread.
- Nothing from a native error message or a user value goes into an exception message, a reject or a log (1.6).
  The managed core keeps counters and enum outcomes only.
- Probe `ChannelCapabilities` once when the channel arrives: set `TimestampedLog` and `CurrentTimeMillis` only when
  the resolved SDK has them (Android 7.5.0+, iOS 7.0.0+; iOS probe is `respondsToSelector:@selector(currentTimeMillis)`).
- On iOS build the native network event with the public `BugseeNetworkEvent` initializer (the native factory returns
  nil in 7.2.0, see `ChannelPlatformFacts.NativeNetworkFactoryReturnsNull`) and still submit through
  `NetworkSubmitter`.
- A lifecycle event is never proof of a report (4.7). `RelaunchedAfterCrash` fires without one.
