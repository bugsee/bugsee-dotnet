using System.Reflection;
using BugseePlugin;

namespace Bugsee.Playground.Tests;

/// <summary>
/// The public API of the Bugsee assembly (net8.0 build) as coverage keys: every exported type as "Type" (nested as "Outer.Inner"),
/// and for classes, structs and interfaces every declared public member name as "Type.Member".
/// </summary>
internal static class PublicSurface
{
    public static IReadOnlyList<string> TypeKeys { get; } = Types().Select(KeyOf).OrderBy(k => k, StringComparer.Ordinal).ToArray();

    public static IReadOnlyList<string> MemberKeys { get; } = Types()
        .Where(t => !t.IsEnum && !typeof(Delegate).IsAssignableFrom(t))
        .SelectMany(t => Members(t).Select(m => KeyOf(t) + "." + m))
        .Distinct()
        .OrderBy(k => k, StringComparer.Ordinal)
        .ToArray();

    private static IEnumerable<Type> Types() =>
        typeof(IBugsee).Assembly.GetExportedTypes();

    private static string KeyOf(Type t) => t.IsNested ? KeyOf(t.DeclaringType!) + "." + t.Name : t.Name;

    private static IEnumerable<string> Members(Type t) => t
        .GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
        .Where(m => m.MemberType is MemberTypes.Method or MemberTypes.Property or MemberTypes.Event or MemberTypes.Field)
        .Where(m => !(m is MethodBase mb && mb.IsSpecialName))
        .Select(m => m.Name)
        .Distinct();
}
