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
        private TextWriter? _originalOut;
        private TextWriter? _originalError;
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
                    _originalOut = _console.Out;
                    _originalError = _console.Error;
                    _console.SetOut(new TeeWriter(_originalOut, _engine, LogSource.StdOut, LogLevel.Info));
                    _console.SetError(new TeeWriter(_originalError, _engine, LogSource.StdErr, LogLevel.Error));
                    _enabled = true;
                    return;
                }

                if (!_enabled)
                {
                    return;
                }
                _enabled = false;
                if (_originalOut != null)
                {
                    _console.SetOut(_originalOut);
                }
                if (_originalError != null)
                {
                    _console.SetError(_originalError);
                }
                _originalOut = null;
                _originalError = null;
                _engine.SetEchoDropRequired(false);
            }
        }

        private sealed class TeeWriter : TextWriter
        {
            private const int MaxPendingChars = 16384;

            [ThreadStatic]
            private static bool _forwarding;

            private readonly TextWriter _original;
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
                if (!_forwarding)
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
