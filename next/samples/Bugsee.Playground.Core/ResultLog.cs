using System.Collections;
using System.Globalization;
using System.Text;

namespace Bugsee.Playground.Core;

/// <summary>A bounded log of what the actions on a screen returned or threw, newest first.</summary>
public sealed class ResultLog
{
    private const int MaxLineLength = 500;
    private readonly object _gate = new();
    private readonly LinkedList<string> _lines = new();

    public ResultLog(int capacity = 50)
    {
        if (capacity < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(capacity), "The capacity must be at least 1.");
        }
        Capacity = capacity;
    }

    public int Capacity { get; }

    public int Count
    {
        get
        {
            lock (_gate)
            {
                return _lines.Count;
            }
        }
    }

    /// <summary>A snapshot, newest first.</summary>
    public IReadOnlyList<string> Lines
    {
        get
        {
            lock (_gate)
            {
                return _lines.ToArray();
            }
        }
    }

    public event EventHandler? Changed;

    public void Add(string line)
    {
        lock (_gate)
        {
            _lines.AddFirst(line);
            while (_lines.Count > Capacity)
            {
                _lines.RemoveLast();
            }
        }
        Raise();
    }

    public void Clear()
    {
        lock (_gate)
        {
            _lines.Clear();
        }
        Raise();
    }

    /// <summary>How a returned value is shown: <c>-> value</c>.</summary>
    public static string FormatValue(object? value) => Limit("-> " + Render(value));

    /// <summary>How a thrown exception is shown: <c>!! TypeName: message</c>, on one line.</summary>
    public static string FormatException(Exception exception) =>
        Limit($"!! {exception.GetType().Name}: {exception.Message.Replace("\r\n", " ").Replace('\n', ' ').Replace('\r', ' ')}");

    public void Run(Action call) => Run<object?>(() =>
    {
        call();
        return OkMarker;
    });

    public void Run<T>(Func<T> call)
    {
        try
        {
            AddResult(call());
        }
        catch (Exception e)
        {
            Add(FormatException(e));
        }
    }

    public async Task RunAsync(Func<Task> call)
    {
        try
        {
            await call().ConfigureAwait(true);
            AddResult(OkMarker);
        }
        catch (Exception e)
        {
            Add(FormatException(e));
        }
    }

    public async Task RunValueAsync<T>(Func<Task<T>> call)
    {
        try
        {
            AddResult(await call().ConfigureAwait(true));
        }
        catch (Exception e)
        {
            Add(FormatException(e));
        }
    }

    private static readonly object OkMarker = new();

    private void AddResult(object? value) => Add(ReferenceEquals(value, OkMarker) ? "-> ok" : FormatValue(value));

    private static string Render(object? value) => value switch
    {
        null => "null",
        string s => "\"" + s + "\"",
        bool b => b ? "true" : "false",
        IDictionary d => "{" + string.Join(", ", Entries(d).Select(e => $"{e.Key}: {Render(e.Value)}")) + "}",
        IEnumerable e => "[" + string.Join(", ", e.Cast<object?>().Select(Render)) + "]",
        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? string.Empty,
    };

    private static IEnumerable<DictionaryEntry> Entries(IDictionary d)
    {
        var en = d.GetEnumerator();
        while (en.MoveNext())
        {
            yield return en.Entry;
        }
    }

    private static string Limit(string line) =>
        line.Length <= MaxLineLength ? line : new StringBuilder(line, 0, MaxLineLength - 1, MaxLineLength).Append('…').ToString();

    private void Raise() => Changed?.Invoke(this, EventArgs.Empty);
}
