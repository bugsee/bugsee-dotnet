using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using BugseePlugin.Internal.Channel;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Safety;

namespace BugseePlugin.Internal.Facade.Capture
{
    /// <summary>The process console, as an interface so tests do not touch the real one.</summary>
    internal interface IConsoleSurface
    {
        TextWriter Out { get; }

        TextWriter Error { get; }

        void SetOut(TextWriter writer);

        void SetError(TextWriter writer);
    }

    /// <summary>The real <see cref="Console"/>.</summary>
    internal sealed class SystemConsoleSurface : IConsoleSurface
    {
        public static SystemConsoleSurface Instance { get; } = new SystemConsoleSurface();

        public TextWriter Out => Console.Out;

        public TextWriter Error => Console.Error;

        public void SetOut(TextWriter writer) => Console.SetOut(writer);

        public void SetError(TextWriter writer) => Console.SetError(writer);
    }

    /// <summary>
    /// Tees <c>Console.Out</c> and <c>Console.Error</c> into the wrapper channel (plan D8). The original writers keep
    /// working; every completed line is also submitted as a StdOut or StdErr log line. Per line, in this order: the channel
    /// submit, the echo note, then the write to the original writer. The note is therefore recorded synchronously before the
    /// original (and with it the process output a debug build captures natively) can show the line, so the native copy is
    /// dropped once by the composite native log filter; submitting first keeps the forwarded copy itself from spending its own
    /// credit (workbook 5.5, 5.6.1). The echo drop is installed before the tee starts (5.5.4).
    /// </summary>
    internal sealed class ConsoleCapture
    {
        private readonly CaptureEngine _engine;
        private readonly IConsoleSurface _console;
        private readonly object _gate = new object();
        private TeeWriter? _outTee;
        private TeeWriter? _errorTee;
        private bool _enabled;

        public ConsoleCapture(CaptureEngine engine, IConsoleSurface console)
        {
            _engine = engine;
            _console = console;
        }

        public bool IsEnabled
        {
            get
            {
                lock (_gate)
                {
                    return _enabled;
                }
            }
        }

        public void SetEnabled(bool enabled)
        {
            // One critical section per transition (flag, echo drop and writer swap together), so a concurrent opposite call sees either
            // none of it or all of it. The engine call only installs a native filter and never calls back into the console.
            lock (_gate)
            {
                if (enabled)
                {
                    if (_enabled)
                    {
                        return;
                    }
                    _engine.SetEchoDropRequired(true);
                    // A tee left behind a writer someone else installed is reactivated, not wrapped again (no double capture).
                    _outTee = Activate(_outTee, _console.Out, LogSource.StdOut, LogLevel.Info, _console.SetOut);
                    _errorTee = Activate(_errorTee, _console.Error, LogSource.StdErr, LogLevel.Error, _console.SetError);
                    _enabled = true;
                    return;
                }

                if (!_enabled)
                {
                    return;
                }
                _enabled = false;
                // Restore only a writer that is still our tee. One installed after us stays; our tee, buried under it, goes inert.
                _outTee = Deactivate(_outTee, _console.Out, _console.SetOut);
                _errorTee = Deactivate(_errorTee, _console.Error, _console.SetError);
                _engine.SetEchoDropRequired(false);
            }
        }

        private TeeWriter Activate(TeeWriter? existing, TextWriter current, LogSource source, LogLevel level, Action<TextWriter> set)
        {
            if (existing != null)
            {
                existing.Active = true;
                return existing;
            }
            var tee = new TeeWriter(current, _engine, source, level);
            set(tee);
            return tee;
        }

        private static TeeWriter? Deactivate(TeeWriter? tee, TextWriter current, Action<TextWriter> set)
        {
            if (tee == null)
            {
                return null;
            }
            if (ReferenceEquals(current, tee))
            {
                set(tee.Original);
                return null;
            }
            tee.Active = false;
            return tee;
        }

        private sealed class TeeWriter : TextWriter
        {
            private const int MaxPendingChars = 16384;

            [ThreadStatic]
            private static bool _forwarding;

            private readonly TextWriter _original;
            private volatile bool _active = true;
            private readonly CaptureEngine _engine;
            private readonly LogSource _source;
            private readonly LogLevel _level;
            private readonly object _gate = new object();
            private readonly StringBuilder _pending = new StringBuilder();

            public TeeWriter(TextWriter original, CaptureEngine engine, LogSource source, LogLevel level)
            {
                _original = original;
                _engine = engine;
                _source = source;
                _level = level;
            }

            public TextWriter Original => _original;

            public bool Active
            {
                get => _active;
                set => _active = value;
            }

            public override Encoding Encoding => _original.Encoding;

            public override IFormatProvider FormatProvider => _original.FormatProvider;

            [System.Diagnostics.CodeAnalysis.AllowNull]
            public override string NewLine
            {
                get => _original.NewLine;
                set => _original.NewLine = value;
            }

            public override void Write(char value) => Accept(value.ToString());

            public override void Write(char[] buffer, int index, int count) => Accept(new string(buffer, index, count));

            public override void Write(string? value)
            {
                if (value != null)
                {
                    Accept(value);
                }
            }

            public override void Flush() => _original.Flush();

            private void Accept(string chunk)
            {
                if (_active && !_forwarding)
                {
                    try
                    {
                        Forward(chunk);
                    }
                    catch (Exception ex)
                    {
                        FacadeDiagnostics.Warn(SafeError.Describe("Console capture", ex));
                    }
                }
                _original.Write(chunk);
            }

            private void Forward(string chunk)
            {
                List<string>? lines = null;
                lock (_gate)
                {
                    _pending.Append(chunk);
                    while (true)
                    {
                        var newline = IndexOfNewline(_pending);
                        if (newline < 0)
                        {
                            break;
                        }
                        var line = _pending.ToString(0, newline).TrimEnd('\r');
                        _pending.Remove(0, newline + 1);
                        (lines ??= new List<string>()).Add(line);
                    }
                    while (_pending.Length > MaxPendingChars)
                    {
                        // No newline in sight: cut the line so the buffer stays bounded.
                        (lines ??= new List<string>()).Add(_pending.ToString(0, MaxPendingChars));
                        _pending.Remove(0, MaxPendingChars);
                    }
                }

                if (lines == null)
                {
                    return;
                }
                _forwarding = true;
                try
                {
                    foreach (var line in lines)
                    {
                        if (line.Length == 0)
                        {
                            continue;
                        }
                        _engine.AddLog(null, line, _level, _source);
                        _engine.Echo.NoteForwarded(line);
                    }
                }
                finally
                {
                    _forwarding = false;
                }
            }

            private static int IndexOfNewline(StringBuilder builder)
            {
                for (var i = 0; i < builder.Length; i++)
                {
                    if (builder[i] == '\n')
                    {
                        return i;
                    }
                }
                return -1;
            }
        }
    }
}
