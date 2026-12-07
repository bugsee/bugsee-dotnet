using Bugsee.Playground.Core;
using Xunit;

namespace Bugsee.Playground.Tests;

public class ShopCartTests
{
    private static readonly ShopProduct Mug = new("p1", "Mug", 9.5m, "mug.png");
    private static readonly ShopProduct Cap = new("p2", "Cap", 12m, "cap.png");

    [Fact]
    public void Starts_empty()
    {
        var cart = new ShopCart();
        Assert.Equal(0, cart.Count);
        Assert.Equal(0m, cart.Total);
    }

    [Fact]
    public void Add_counts_items_and_sums_the_total()
    {
        var cart = new ShopCart();
        Assert.Equal(1, cart.Add(Mug));
        Assert.Equal(2, cart.Add(Mug));
        Assert.Equal(3, cart.Add(Cap));
        Assert.Equal(3, cart.Count);
        Assert.Equal(31m, cart.Total);
    }

    [Fact]
    public void Clear_empties_the_cart()
    {
        var cart = new ShopCart();
        cart.Add(Mug);
        cart.Clear();
        Assert.Equal(0, cart.Count);
    }
}

public class FlakyGateTests
{
    [Fact]
    public void Off_never_fails()
    {
        var gate = new FlakyGate();
        for (var i = 0; i < 9; i++)
        {
            Assert.False(gate.NextLoadFails());
        }
    }

    [Fact]
    public void On_fails_one_load_in_three_the_third()
    {
        var gate = new FlakyGate { Enabled = true };
        var results = Enumerable.Range(0, 6).Select(_ => gate.NextLoadFails()).ToArray();
        Assert.Equal(new[] { false, false, true, false, false, true }, results);
    }

    [Fact]
    public void Switching_off_and_on_restarts_the_count()
    {
        var gate = new FlakyGate { Enabled = true };
        gate.NextLoadFails();
        gate.NextLoadFails();
        gate.Enabled = false;
        gate.Enabled = true;
        Assert.False(gate.NextLoadFails());
        Assert.False(gate.NextLoadFails());
        Assert.True(gate.NextLoadFails());
    }
}
