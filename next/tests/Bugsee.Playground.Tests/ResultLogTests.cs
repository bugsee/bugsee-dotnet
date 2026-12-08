using Bugsee.Playground.Core;
using BugseePlugin;
using Xunit;

namespace Bugsee.Playground.Tests;

public class ResultLogTests
{
    [Fact]
    public void Lines_are_newest_first()
    {
        var log = new ResultLog();
        log.Add("one");
        log.Add("two");
        Assert.Equal(new[] { "two", "one" }, log.Lines);
        Assert.Equal(2, log.Count);
    }

    [Fact]
    public void The_ring_buffer_drops_the_oldest_beyond_capacity()
    {
        var log = new ResultLog(3);
        for (var i = 1; i <= 5; i++)
        {
            log.Add($"l{i}");
        }
        Assert.Equal(new[] { "l5", "l4", "l3" }, log.Lines);
        Assert.Equal(3, log.Count);
        Assert.Equal(3, log.Capacity);
    }

    [Fact]
    public void The_default_capacity_is_fifty()
    {
        var log = new ResultLog();
        for (var i = 0; i < 80; i++)
        {
            log.Add("x");
        }
        Assert.Equal(50, log.Count);
    }

    [Fact]
    public void A_capacity_below_one_is_rejected() => Assert.Throws<ArgumentOutOfRangeException>(() => new ResultLog(0));

    [Fact]
    public void Clear_empties_and_every_change_raises_Changed()
    {
        var log = new ResultLog();
        var changes = 0;
        log.Changed += (_, _) => changes++;
        log.Add("a");
        log.Clear();
        Assert.Empty(log.Lines);
        Assert.Equal(2, changes);
    }

    [Fact]
    public void Lines_is_a_snapshot()
    {
        var log = new ResultLog();
        log.Add("a");
        var snap = log.Lines;
        log.Add("b");
        Assert.Single(snap);
    }

    [Theory]
    [InlineData(null, "-> null")]
    [InlineData("hi", "-> \"hi\"")]
    [InlineData(true, "-> true")]
    [InlineData(false, "-> false")]
    [InlineData(42, "-> 42")]
    [InlineData(1.5, "-> 1.5")]
    public void Returned_values_are_formatted(object? value, string expected) => Assert.Equal(expected, ResultLog.FormatValue(value));

    [Fact]
    public void Enums_use_their_names_and_collections_list_their_items()
    {
        Assert.Equal("-> Launched", ResultLog.FormatValue(BugseeStatus.Launched));
        Assert.Equal("-> [1, \"a\", null]", ResultLog.FormatValue(new object?[] { 1, "a", null }));
        Assert.Equal("-> {k: 1}", ResultLog.FormatValue(new Dictionary<string, object> { ["k"] = 1 }));
    }

    [Fact]
    public void Numbers_ignore_the_current_culture()
    {
        var old = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("de-DE");
            Assert.Equal("-> 1.5", ResultLog.FormatValue(1.5));
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = old;
        }
    }

    [Fact]
    public void Exceptions_show_type_and_message_on_one_line()
    {
        Assert.Equal("!! InvalidOperationException: bad state", ResultLog.FormatException(new InvalidOperationException("bad state")));
        Assert.Equal("!! ArgumentException: a b", ResultLog.FormatException(new ArgumentException("a\r\nb")));
    }

    [Fact]
    public void Very_long_lines_are_cut_with_an_ellipsis()
    {
        var line = ResultLog.FormatValue(new string('x', 2000));
        Assert.True(line.Length <= 500);
        Assert.EndsWith("…", line);
    }

    [Fact]
    public void Run_logs_ok_for_a_void_call_the_value_for_a_function_and_the_exception_for_a_throw()
    {
        var log = new ResultLog();
        log.Run(() => { });
        log.Run(() => 7);
        log.Run((Func<int>)(() => throw new NotSupportedException("nope")));
        Assert.Equal(new[] { "!! NotSupportedException: nope", "-> 7", "-> ok" }, log.Lines);
    }

    [Fact]
    public async Task RunAsync_does_the_same_for_tasks()
    {
        var log = new ResultLog();
        await log.RunAsync(() => Task.CompletedTask);
        await log.RunValueAsync(() => Task.FromResult("v"));
        await log.RunAsync(async () => { await Task.Yield(); throw new TimeoutException("slow"); });
        Assert.Equal(new[] { "!! TimeoutException: slow", "-> \"v\"", "-> ok" }, log.Lines);
    }
}
