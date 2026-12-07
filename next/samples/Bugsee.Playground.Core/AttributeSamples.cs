namespace Bugsee.Playground.Core;

/// <summary>One attribute value to try with <c>Bugsee.SetAttribute</c>.</summary>
/// <param name="Key">A stable id suffix, such as <c>int</c>.</param>
/// <param name="Label">Button text.</param>
/// <param name="Name">The attribute name passed.</param>
/// <param name="Value">The value passed.</param>
/// <param name="ValueText">The C# expression for <see cref="Value"/>, as shown in the call text.</param>
/// <param name="Accepted">True when <c>SetAttribute</c> returns true (documented rules in docs/facade/p3-data.md).</param>
/// <param name="Why">One line: the rule behind <see cref="Accepted"/>.</param>
public sealed record AttributeSample(string Key, string Label, string Name, object Value, string ValueText, bool Accepted, string Why)
{
    public string CallText => $"Bugsee.SetAttribute({(Name.Length == 0 ? "\"\"" : "\"" + Name + "\"")}, {ValueText})";
}

/// <summary>Every attribute value type the facade accepts, and the invalid ones it refuses (returns false and writes one warning, never throws).</summary>
public static class AttributeSamples
{
    public static IReadOnlyList<AttributeSample> Valid => throw new NotImplementedException();

    public static IReadOnlyList<AttributeSample> Invalid => throw new NotImplementedException();

    public static IReadOnlyList<AttributeSample> All => Valid.Concat(Invalid).ToArray();
}
