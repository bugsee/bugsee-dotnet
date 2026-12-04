using System;
using System.Collections.Generic;
using System.Threading;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Safety;

namespace BugseePlugin.Internal.Facade.Performance
{
    /// <summary>
    /// The app's handle to a span (plan J1). It owns the native handle (an opaque object, or <c>null</c> when there is no native span:
    /// plain net8.0, or the SDK declined), enforces "finish once", releases the handle on finish so a finished span retains
    /// nothing native, drops unfinished children when it finishes (the native SDKs release them with their parent), and is dead
    /// once the SDK session that started it ended. Native calls are made inline with no lock held. Every public member is
    /// wrapped in <see cref="Guard"/>; warnings name parameters, never values.
    /// </summary>
    internal class ManagedSpan : IBugseeSpan
    {
        private readonly INativePerformance _native;
        private readonly long _session;
        private readonly object _gate = new object();
        private object? _handle;
        private int _state; // 0 = live, 1 = finished or released
        private HashSet<ManagedSpan>? _children;
        private string? _name;
        private string? _description;

        public ManagedSpan(INativePerformance native, long session, object? handle, string operation, string? description, string? name, ManagedSpan? parent)
        {
            _native = native;
            _session = session;
            _handle = handle;
            Operation = operation;
            _description = description;
            _name = name;
            Parent = parent;
        }

        /// <summary>The span this one was started under (for the active-span walk); kept after finish.</summary>
        public ManagedSpan? Parent { get; }

        public string Operation { get; }

        public string? Description => Volatile.Read(ref _description);

        public string? Name => Volatile.Read(ref _name);

        public bool IsFinished => Guard.Run(() => !IsAlive(), true);

        public IBugseeSpan SetName(string name)
        {
            Guard.Run(() => DoSetName(name));
            return this;
        }

        public IBugseeSpan SetDescription(string? description)
        {
            Guard.Run(() => DoSetDescription(description));
            return this;
        }

        public IBugseeSpan SetAttribute(string key, object value)
        {
            Guard.Run(() => DoSetAttribute(key, value));
            return this;
        }

        public IBugseeSpan SetStatus(BugseeSpanStatus status)
        {
            Guard.Run(() => DoSetStatus(status));
            return this;
        }

        public IBugseeSpan StartChild(string operation, string? description = null) =>
            Guard.Run(() => DoStartChild(operation, description), (IBugseeSpan)NoopSpan.Instance);

        public void Finish(BugseeSpanStatus? status = null) => Guard.Run(() => DoFinish(status));

        public void Dispose() => Finish();

        /// <summary>
        /// Starts a child under this span, or returns null when this span is not live. When this span has a native handle the child is
        /// a native child and is released with this span; otherwise it is a native root span (the SDK decides) that this span does not own.
        /// </summary>
        public ManagedSpan? TryStartChild(string operation, string? description)
        {
            if (!TryLive(out var parentHandle))
            {
                return null;
            }

            var op = SurrogateSanitizer.Sanitize(operation)!;
            var desc = SurrogateSanitizer.Sanitize(description);
            object? handle;
            if (parentHandle != null)
            {
                handle = Guard.Run<object?>(() => _native.StartChild(parentHandle, op, desc), null, "StartChild");
            }
            else
            {
                handle = Guard.Run<object?>(() => _native.StartSpan(op, desc), null, "StartSpan");
            }

            var child = new ManagedSpan(_native, _session, handle, op, desc, null, this);
            if (parentHandle != null && handle != null && !Adopt(child))
            {
                child.Release();
            }
            return child;
        }

        private void DoSetName(string? name)
        {
            if (string.IsNullOrEmpty(name))
            {
                Guard.InvalidArgument("name", "SetName");
                return;
            }
            if (!TryLive(out var handle))
            {
                return;
            }

            var clean = SurrogateSanitizer.Sanitize(name)!;
            Volatile.Write(ref _name, clean);
            if (handle != null)
            {
                _native.SetName(handle, clean);
            }
        }

        private void DoSetDescription(string? description)
        {
            if (!TryLive(out var handle))
            {
                return;
            }

            var clean = SurrogateSanitizer.Sanitize(description);
            Volatile.Write(ref _description, clean);
            if (handle != null)
            {
                _native.SetDescription(handle, clean);
            }
        }

        private void DoSetAttribute(string? key, object? value)
        {
            var check = AttributeValidator.Validate(key, value);
            if (!check.IsValid)
            {
                Guard.InvalidArgument(check.Reason == AttributeRejection.NameMissing ? "key" : "value", "SetAttribute");
                return;
            }
            if (!TryLive(out var handle) || handle == null)
            {
                return;
            }

            _native.SetAttribute(handle, SurrogateSanitizer.Sanitize(key)!, value is string text ? SurrogateSanitizer.Sanitize(text)! : value!);
        }

        private void DoSetStatus(BugseeSpanStatus status)
        {
            if (!Enum.IsDefined(typeof(BugseeSpanStatus), status))
            {
                Guard.InvalidArgument("status", "SetStatus");
                return;
            }
            if (TryLive(out var handle) && handle != null)
            {
                _native.SetStatus(handle, status);
            }
        }

        private IBugseeSpan DoStartChild(string? operation, string? description)
        {
            if (string.IsNullOrEmpty(operation))
            {
                Guard.InvalidArgument("operation", "StartChild");
                return NoopSpan.Instance;
            }
            return (IBugseeSpan?)TryStartChild(operation, description) ?? NoopSpan.Instance;
        }

        private void DoFinish(BugseeSpanStatus? status)
        {
            if (status.HasValue && !Enum.IsDefined(typeof(BugseeSpanStatus), status.Value))
            {
                Guard.InvalidArgument("status", "Finish");
                status = null;
            }
            if (Interlocked.CompareExchange(ref _state, 1, 0) != 0)
            {
                return;
            }

            var handle = Interlocked.Exchange(ref _handle, null);
            ReleaseChildren();
            Parent?.Forget(this);
            if (handle != null && _native.Session == _session)
            {
                _native.Finish(handle, status);
            }
        }

        /// <summary>The parent finished (or the span could not be adopted): mark finished without a native call and release the handle.</summary>
        private void Release()
        {
            if (Interlocked.CompareExchange(ref _state, 1, 0) != 0)
            {
                return;
            }
            Interlocked.Exchange(ref _handle, null);
            ReleaseChildren();
        }

        private void ReleaseChildren()
        {
            var pending = new Stack<ManagedSpan>();
            foreach (var child in TakeChildren())
            {
                pending.Push(child);
            }
            while (pending.Count > 0)
            {
                var span = pending.Pop();
                if (Interlocked.CompareExchange(ref span._state, 1, 0) != 0)
                {
                    continue;
                }
                Interlocked.Exchange(ref span._handle, null);
                foreach (var grandchild in span.TakeChildren())
                {
                    pending.Push(grandchild);
                }
            }
        }

        private List<ManagedSpan> TakeChildren()
        {
            lock (_gate)
            {
                var taken = _children == null ? new List<ManagedSpan>() : new List<ManagedSpan>(_children);
                _children = null;
                return taken;
            }
        }

        private bool Adopt(ManagedSpan child)
        {
            lock (_gate)
            {
                if (Volatile.Read(ref _state) != 0)
                {
                    return false;
                }
                (_children ??= new HashSet<ManagedSpan>()).Add(child);
                return true;
            }
        }

        private void Forget(ManagedSpan child)
        {
            lock (_gate)
            {
                _children?.Remove(child);
            }
        }

        private bool IsAlive() => Volatile.Read(ref _state) == 0 && _native.Session == _session;

        /// <summary>True when the span still accepts changes; <paramref name="handle"/> is its native handle (null when it has none).</summary>
        private bool TryLive(out object? handle)
        {
            handle = null;
            if (!IsAlive())
            {
                return false;
            }
            handle = Volatile.Read(ref _handle);
            return true;
        }
    }

    /// <summary>The root span of a trace.</summary>
    internal sealed class ManagedTransaction : ManagedSpan, IBugseeTransaction
    {
        public ManagedTransaction(INativePerformance native, long session, object? handle, string name, string operation)
            : base(native, session, handle, operation, null, name, null)
        {
        }
    }
}
