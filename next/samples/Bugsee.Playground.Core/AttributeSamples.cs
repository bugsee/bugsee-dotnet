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
    public static IReadOnlyList<AttributeSample> Valid { get; } = new[]
    {
        new AttributeSample("string", "String", "pg_string", "hello", "\"hello\"", true, "text up to 1024 UTF-16 units"),
        new AttributeSample("string-max", "String of 1024 characters", "pg_string_max", new string('x', 1024), "new string('x', 1024)", true, "1024 units is the longest accepted text"),
        new AttributeSample("int", "Int", "pg_int", 42, "42", true, "integers are accepted"),
        new AttributeSample("long", "Long", "pg_long", 9_000_000_000L, "9_000_000_000L", true, "integers below 2^63 in magnitude"),
        new AttributeSample("short", "Short", "pg_short", (short)7, "(short)7", true, "any integer type"),
        new AttributeSample("byte", "Byte", "pg_byte", (byte)255, "(byte)255", true, "any integer type"),
        new AttributeSample("bool", "Bool", "pg_bool", true, "true", true, "booleans are accepted"),
        new AttributeSample("double", "Double", "pg_double", 3.14, "3.14", true, "finite floating point"),
        new AttributeSample("float", "Float", "pg_float", 1.5f, "1.5f", true, "finite floating point"),
    };

    public static IReadOnlyList<AttributeSample> Invalid { get; } = new[]
    {
        new AttributeSample("empty-name", "Empty name", "", "v", "\"v\"", false, "the name must not be empty"),
        new AttributeSample("string-long", "String of 1025 characters", "pg_string_long", new string('x', 1025), "new string('x', 1025)", false, "text over 1024 UTF-16 units"),
        new AttributeSample("nan", "NaN", "pg_nan", double.NaN, "double.NaN", false, "floating point must be finite"),
        new AttributeSample("infinity", "Infinity", "pg_inf", double.PositiveInfinity, "double.PositiveInfinity", false, "floating point must be finite"),
        new AttributeSample("ulong-big", "ulong.MaxValue", "pg_ulong", ulong.MaxValue, "ulong.MaxValue", false, "magnitude must be below 2^63"),
        new AttributeSample("long-min", "long.MinValue", "pg_long_min", long.MinValue, "long.MinValue", false, "magnitude must be below 2^63"),
        new AttributeSample("datetime", "DateTime", "pg_datetime", new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), "new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)", false, "only text, booleans and numbers are attributes"),
        new AttributeSample("array", "Array", "pg_array", new[] { 1, 2 }, "new[] { 1, 2 }", false, "only text, booleans and numbers are attributes"),
    };

    public static IReadOnlyList<AttributeSample> All => Valid.Concat(Invalid).ToArray();
}
