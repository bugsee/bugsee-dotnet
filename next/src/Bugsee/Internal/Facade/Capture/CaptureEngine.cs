using System;
using BugseePlugin.Internal.Lifecycle;
using System.Threading;
using BugseePlugin.Internal.Channel;

namespace BugseePlugin.Internal.Facade.Capture
{
    /// <summary>
    /// The capture logic: submits logs, network events and breadcrumbs through the wrapper channel (always with
    /// requiresFiltering = true, so the app's native filters still run) and owns the user filter slots, the console echo
    /// table and the composite native filters. Everything under it is the existing wrapper layer (Internal/Channel).
    ///
    /// Two kinds of filter coexist (plan D1):
    /// - PRE-SUBMIT filters (wrapper, Flutter style) run inside the submitters before an item enters the channel.
    /// - USER filters (the app's <c>SetLogFilter</c> and friends) are installed natively; the SDK runs them on everything
    ///   it records, including what came through the channel. The native log filter is a COMPOSITE: the console echo drop
    ///   first (workbook 5.5.1 to 5.5.3), then the user's callback with a deadline.
    /// Filter installs are synchronous and inline (workbook 5.6.1); the engine never posts and holds no lock across a native call.
    /// </summary>
    internal sealed class CaptureEngine
    {
        private readonly INativeCapture _native;
        private readonly ChannelHolder? _holder;
        private readonly ProductionGate? _production;
        private readonly LogSubmitter? _logs;
        private readonly NetworkSubmitter? _network;
        private readonly BreadcrumbSubmitter? _crumbs;
        private readonly ConsoleEchoTable _echo;
        private readonly FilterBridge<LogEvent> _logBridge;
        private readonly FilterBridge<NetworkEventRecord> _networkBridge;
        private readonly FilterBridge<BreadcrumbRecord> _crumbBridge;

        private ManagedFilter<LogEvent>? _userLog;
        private ManagedFilter<NetworkEventRecord>? _userNetwork;
        private ManagedFilter<BreadcrumbRecord>? _userCrumb;
        private int _echoRequired;
        private int _echoTrace;
        private int _httpEchoArmed;
        private readonly HttpEchoTable _httpEcho;
        private int _logInstalled;
        private int _networkInstalled;
        private int _crumbInstalled;

        public CaptureEngine(INativeCapture native, IClock clock, IScheduler scheduler, IConsoleSurface? console = null, ITraceSurface? trace = null, ProductionGate? production = null)
        {
            _production = production;
            Console = new ConsoleCapture(this, console ?? SystemConsoleSurface.Instance);
            Trace = new TraceCapture(trace ?? SystemTraceSurface.Instance);
            _native = native ?? throw new ArgumentNullException(nameof(native));
            _echo = new ConsoleEchoTable(clock);
            _httpEcho = new HttpEchoTable(clock);
            _logBridge = new FilterBridge<LogEvent>(scheduler);
            _networkBridge = new FilterBridge<NetworkEventRecord>(scheduler);
            _crumbBridge = new FilterBridge<BreadcrumbRecord>(scheduler);

            _holder = native.Channel;
            if (_holder != null)
            {
                if (production != null) _holder.AttachProductionGate(production);
                _logs = new LogSubmitter(_holder, new FilterPipeline<LogEvent>(scheduler), clock);
                _network = new NetworkSubmitter(_holder, new FilterPipeline<NetworkEventRecord>(scheduler));
                _crumbs = new BreadcrumbSubmitter(_holder, new FilterPipeline<BreadcrumbRecord>(scheduler), clock: clock);
            }
        }

        /// <summary>False on plain net8.0: nothing to submit to.</summary>
        public bool IsAvailable => _holder != null;

        public ConsoleEchoTable Echo => _echo;

        /// <summary>The console tee (plan D8).</summary>
        public ConsoleCapture Console { get; }

        /// <summary>The trace listener installer (plan D7).</summary>
        public TraceCapture Trace { get; }

        /// <summary>The capture limit for one network body, read from the seam each time (a launch option).</summary>
        public int MaxNetworkBodyBytes => _native.MaxNetworkBodyBytes;

        public bool AddLog(string? tag, string? text, LogLevel? level, LogSource source)
        {
            if (_logs == null || text == null) return false;
            if (_production?.Refuse() == true) return false;
            using (SubmitScope.Enter())
            {
                _logs.Log(tag, text, level, source);
            }
            return true;
        }

        /// <summary>
        /// Runs the app's log filter for a line written with <c>Bugsee.Log</c> when the SDK would not (<see cref="INativeCapture.NativeFiltersExplicitLog"/>
        /// false), then hands the decision to <paramref name="deliver"/> (null drops the line). Fail closed: a filter that throws or misses
        /// its deadline drops the line. With no user filter, or when the SDK filters these lines itself, the line is delivered unchanged.
        /// </summary>
        public void FilterExplicitLog(string message, LogLevel? level, Action<LogEvent?> deliver)
        {
            var user = Volatile.Read(ref _userLog);
            if (user == null || _native.NativeFiltersExplicitLog)
            {
                deliver(new LogEvent(null, message, level, LogSource.Custom, -1));
                return;
            }
            _logBridge.Run(new LogEvent(null, message, level, LogSource.Custom, -1), user, deliver, DeadlineFor(FilterKind.Log));
        }

        /// <summary>
        /// Records a line the <see cref="BugseeTraceListener"/> produced. The platform's own trace listener writes the same text to the
        /// process log, which the SDK captures as a second line, so the echo drop is armed (and a credit noted before the submit, so the
        /// forward never races its own echo) and the process-log copy is dropped once, before the app's filter sees it (V finding logs.trace-once).
        /// Only where the platform echoes (<see cref="INativeCapture.NativeEchoesTraceToProcessLog"/>), and only for an untagged line: the
        /// process-log copy of a line with a category or source carries it, so the plain text would never match and the credit would linger.
        /// </summary>
        public bool AddTraceLog(string? tag, string text, LogLevel? level)
        {
            if (_logs == null) return false;
            if (_production?.Refuse() == true) return false;
            if (tag == null && _native.NativeEchoesTraceToProcessLog)
            {
                if (Interlocked.Exchange(ref _echoTrace, 1) == 0)
                {
                    SyncLogInstall();
                }
                _echo.NoteForwarded(text);
            }
            return AddLog(tag, text, level, LogSource.Custom);
        }

        /// <summary>
        /// Submits one stage of an <c>HttpClient</c> exchange the wrapper records. Where the SDK records that traffic too
        /// (<see cref="INativeCapture.NativeCapturesHttpClientTraffic"/>) the exchange is noted first, so the SDK's copy is dropped once.
        /// </summary>
        public bool AddHttpEvent(NetworkEventRecord networkEvent)
        {
            if (_network == null || networkEvent == null) return false;
            if (_production?.Refuse() == true) return false;
            if (_native.NativeCapturesHttpClientTraffic)
            {
                _httpEcho.NoteWrapperEvent(networkEvent.Id, networkEvent.Method, networkEvent.Url, string.Equals(networkEvent.Stage, "Before", StringComparison.OrdinalIgnoreCase));
                if (Interlocked.Exchange(ref _httpEchoArmed, 1) == 0)
                {
                    SyncNetworkInstall();
                }
            }
            return AddNetworkEvent(networkEvent);
        }

        public bool AddNetworkEvent(NetworkEventRecord networkEvent)
        {
            if (_network == null || networkEvent == null) return false;
            if (_production?.Refuse() == true) return false;
            _network.Add(networkEvent);
            return true;
        }

        public bool AddBreadcrumb(BreadcrumbRecord breadcrumb)
        {
            if (_crumbs == null || breadcrumb == null) return false;
            if (_production?.Refuse() == true) return false;
            return _crumbs.Add(breadcrumb) == BreadcrumbSubmitter.BreadcrumbResult.Accepted;
        }

        /// <summary>The user's log filter (native slot, composite with the echo drop). Null removes it.</summary>
        public void SetUserLogFilter(ManagedFilter<LogEvent>? filter)
        {
            Volatile.Write(ref _userLog, filter);
            SyncLogInstall();
        }

        public void SetUserNetworkFilter(ManagedFilter<NetworkEventRecord>? filter)
        {
            Volatile.Write(ref _userNetwork, filter);
            SyncNetworkInstall();
        }

        public void SetUserBreadcrumbFilter(ManagedFilter<BreadcrumbRecord>? filter)
        {
            Volatile.Write(ref _userCrumb, filter);
            SyncCrumbInstall();
        }

        /// <summary>Wrapper filters that run BEFORE submit (Flutter style); the native filters still run after.</summary>
        public void SetPreSubmitLogFilter(ManagedFilter<LogEvent>? filter) => _logs?.SetFilter(filter);

        public void SetPreSubmitNetworkFilter(ManagedFilter<NetworkEventRecord>? filter) => _network?.SetFilter(filter);

        public void SetPreSubmitBreadcrumbFilter(ManagedFilter<BreadcrumbRecord>? filter) => _crumbs?.SetFilter(filter);

        /// <summary>Console capture needs the echo drop: the composite native log filter is installed while this is true.</summary>
        public void SetEchoDropRequired(bool required)
        {
            Volatile.Write(ref _echoRequired, required ? 1 : 0);
            SyncLogInstall();
        }

        private TimeSpan? DeadlineFor(FilterKind kind) => FilterDeadlinePolicy.For(kind, _holder?.Current?.Platform.Platform);

        private void NativeLog(LogEvent line, bool isProtected, bool fromWrapper, Action<LogEvent?> decide)
        {
            // The echo drop comes first and ahead of the user's filter (5.5.2); a protected line is kept (5.5.3), and so is a
            // wrapper-origin line: the forwarded copy must never spend the credit meant for the native echo.
            if (!fromWrapper && _echo.Classify(line.Text, isProtected) == EchoVerdict.DropAsEcho)
            {
                Answer(decide, null);
                return;
            }

            var user = Volatile.Read(ref _userLog);
            if (user == null)
            {
                Answer(decide, line);
                return;
            }
            _logBridge.Run(line, user, decide, DeadlineFor(FilterKind.Log));
        }

        private void NativeNetwork(NetworkEventRecord networkEvent, Action<NetworkEventRecord?> decide)
        {
            if (_native.NativeCapturesHttpClientTraffic && _httpEcho.IsEcho(networkEvent.Id, networkEvent.Method, networkEvent.Url, networkEvent.Stage))
            {
                Answer(decide, null);
                return;
            }
            var user = Volatile.Read(ref _userNetwork);
            if (user == null)
            {
                Answer(decide, networkEvent);
                return;
            }
            _networkBridge.Run(networkEvent, user, decide, DeadlineFor(FilterKind.Network));
        }

        private void NativeBreadcrumb(BreadcrumbRecord crumb, Action<BreadcrumbRecord?> decide)
        {
            var user = Volatile.Read(ref _userCrumb);
            if (user == null)
            {
                Answer(decide, crumb);
                return;
            }
            _crumbBridge.Run(crumb, user, decide, DeadlineFor(FilterKind.Breadcrumb));
        }

        private void SyncLogInstall()
            => Sync(ref _logInstalled, () => Volatile.Read(ref _userLog) != null || Volatile.Read(ref _echoRequired) != 0 || Volatile.Read(ref _echoTrace) != 0, on => _native.SetLogFilter(on ? NativeLog : (NativeLogFilter?)null));

        private void SyncNetworkInstall()
            => Sync(ref _networkInstalled, () => Volatile.Read(ref _userNetwork) != null || Volatile.Read(ref _httpEchoArmed) != 0, on => _native.SetNetworkEventFilter(on ? NativeNetwork : (ManagedFilter<NetworkEventRecord>?)null));

        private void SyncCrumbInstall()
            => Sync(ref _crumbInstalled, () => Volatile.Read(ref _userCrumb) != null, on => _native.SetBreadcrumbFilter(on ? NativeBreadcrumb : (ManagedFilter<BreadcrumbRecord>?)null));

        /// <summary>
        /// Brings the native slot in line with what is wanted NOW, without a lock: re-checks after the native call so two racing
        /// setters converge on the last wish.
        /// </summary>
        private static void Sync(ref int installed, Func<bool> wanted, Action<bool> apply)
        {
            for (var i = 0; i < 4; i++)
            {
                var want = wanted();
                if ((want ? 1 : 0) == Volatile.Read(ref installed))
                {
                    return;
                }
                apply(want);
                Volatile.Write(ref installed, want ? 1 : 0);
            }
        }

        private static void Answer<T>(Action<T?> decide, T? result) where T : class
        {
            try
            {
                decide(result);
            }
            catch (Exception)
            {
            }
        }
    }
}
