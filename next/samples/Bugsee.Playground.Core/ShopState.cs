namespace Bugsee.Playground.Core;

/// <summary>A product of the demo shop. <see cref="Image"/> is the name of a bundled placeholder image.</summary>
public sealed record ShopProduct(string Id, string Name, decimal Price, string Image);

/// <summary>The cart of the demo shop.</summary>
public sealed class ShopCart
{
    private readonly List<ShopProduct> _items = new();

    public int Count => _items.Count;

    public decimal Total => _items.Sum(p => p.Price);

    public IReadOnlyList<ShopProduct> Items => _items;

    /// <summary>Adds one item and returns the new item count.</summary>
    public int Add(ShopProduct product)
    {
        _items.Add(product);
        return _items.Count;
    }

    public void Clear() => _items.Clear();
}

/// <summary>The products screen's "flaky" toggle: while on, every third load fails with a 500.</summary>
public sealed class FlakyGate
{
    public const int Period = 3;
    private bool _enabled;
    private int _loads;

    public bool Enabled
    {
        get => _enabled;
        set
        {
            if (_enabled != value)
            {
                _enabled = value;
                _loads = 0;
            }
        }
    }

    /// <summary>Counts one load and says whether it must fail.</summary>
    public bool NextLoadFails()
    {
        if (!_enabled)
        {
            return false;
        }
        _loads++;
        return _loads % Period == 0;
    }
}
