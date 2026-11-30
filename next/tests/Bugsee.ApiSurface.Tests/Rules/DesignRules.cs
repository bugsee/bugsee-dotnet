using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace BugseePlugin.ApiSurface.Tests.Rules;

internal sealed record Violation(string Rule, string Where);

/// <summary>
/// The reflection rules of docs/facade/design-rules.md, section "Guards". They read metadata only (MetadataLoadContext),
/// so they run over the android and ios builds on a plain host. Each takes a type filter so the fixture tests can aim
/// them at deliberately bad code.
/// </summary>
internal static class DesignRules
{
    /// <summary>The old synchronous names that keep returning Task without the Async suffix (design rule 5).</summary>
    public static readonly IReadOnlySet<string> LegacyAsyncNames = new HashSet<string>(StringComparer.Ordinal)
    {
        "Stop", "DeleteCollectedDataOnDevice", "LogException", "LogUnhandledException",
    };

    /// <summary>Static members of Bugsee that have no instance counterpart on IBugsee.</summary>
    public static readonly IReadOnlySet<string> StaticOnly = new HashSet<string>(StringComparer.Ordinal)
    {
        "GetInstance", "Instance",
    };

    private const BindingFlags Declared =
        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    private static bool IsApi(MethodBase m) => m.IsPublic || m.IsFamily || m.IsFamilyOrAssembly;

    private static IEnumerable<Type> Types(Assembly assembly, Func<Type, bool> include) =>
        assembly.GetTypes().Where(include);

    private static bool Has(IEnumerable<CustomAttributeData> data, string attributeFullName) =>
        data.Any(a => a.AttributeType.FullName == attributeFullName);

    private const string NullableContext = "System.Runtime.CompilerServices.NullableContextAttribute";
    private const string Nullable = "System.Runtime.CompilerServices.NullableAttribute";

    // ---------- nullability ----------

    /// <summary>
    /// Every public signature that mentions a reference type is compiled with nullable annotations on (design rule 4).
    /// A signature is "oblivious" when neither the member, nor any enclosing type, nor any of its parameters carries a
    /// nullable context or annotation attribute: that is what code under "#nullable disable" looks like in metadata.
    /// </summary>
    public static IReadOnlyList<Violation> Nullability(Assembly assembly, Func<Type, bool> include)
    {
        var found = new List<Violation>();
        foreach (var type in Types(assembly, include))
        {
            var typeAnnotated = ContextOnTypeChain(type);
            var isDelegate = type.BaseType?.FullName == "System.MulticastDelegate";
            foreach (var m in type.GetMembers(Declared))
            {
                // The compiler writes a delegate's constructor, BeginInvoke and EndInvoke; the author only writes Invoke.
                if (isDelegate && m.Name != "Invoke")
                {
                    continue;
                }
                var (api, hasReference, annotated) = Inspect(m);
                if (!api || !hasReference || typeAnnotated || annotated)
                {
                    continue;
                }
                found.Add(new Violation("nullability", type.FullName + "." + m.Name));
            }
        }
        return found;
    }

    private static bool ContextOnTypeChain(Type type)
    {
        for (Type? t = type; t != null; t = t.DeclaringType)
        {
            if (Has(t.GetCustomAttributesData(), NullableContext))
            {
                return true;
            }
        }
        return false;
    }

    private static (bool Api, bool HasReference, bool Annotated) Inspect(MemberInfo member)
    {
        switch (member)
        {
            case MethodBase mb when !mb.IsSpecialName || mb is ConstructorInfo:
                return (IsApi(mb), mb is MethodInfo mi && IsRef(mi.ReturnType) || mb.GetParameters().Any(p => IsRef(p.ParameterType)),
                    MethodAnnotated(mb));
            case PropertyInfo pi:
                var accessor = pi.GetMethod ?? pi.SetMethod;
                var api = accessor != null && IsApi(accessor);
                return (api, IsRef(pi.PropertyType) && api,
                    Has(pi.GetCustomAttributesData(), Nullable) || (accessor != null && MethodAnnotated(accessor)));
            case FieldInfo fi when !fi.IsSpecialName:
                return (fi.IsPublic || fi.IsFamily || fi.IsFamilyOrAssembly, IsRef(fi.FieldType), Has(fi.GetCustomAttributesData(), Nullable));
            case EventInfo ei:
                var add = ei.AddMethod;
                return (add != null && IsApi(add), IsRef(ei.EventHandlerType!), Has(ei.GetCustomAttributesData(), Nullable));
            default:
                return (false, false, false);
        }
    }

    private static bool MethodAnnotated(MethodBase m) =>
        Has(m.GetCustomAttributesData(), NullableContext)
        || Has(m.GetCustomAttributesData(), Nullable)
        || m.GetParameters().Any(p => Has(p.GetCustomAttributesData(), Nullable))
        || (m is MethodInfo mi && Has(mi.ReturnParameter.GetCustomAttributesData(), Nullable));

    private static bool IsRef(Type t) => !t.IsValueType && !t.IsPointer && t.FullName != "System.Void" && !t.IsGenericParameter;

    // ---------- async naming ----------

    public static IReadOnlyList<Violation> AsyncNaming(Assembly assembly, Func<Type, bool> include)
    {
        var found = new List<Violation>();
        foreach (var type in Types(assembly, include))
        {
            foreach (var m in type.GetMethods(Declared).Where(m => !m.IsSpecialName && IsApi(m)))
            {
                var where = type.FullName + "." + m.Name;
                if (IsTaskLike(m.ReturnType))
                {
                    if (!m.Name.EndsWith("Async", StringComparison.Ordinal) && !LegacyAsyncNames.Contains(m.Name))
                    {
                        found.Add(new Violation("async-naming", where + " returns a task and does not end in Async"));
                    }
                }
                else if (m.ReturnType.FullName == "System.Void" && Has(m.GetCustomAttributesData(), "System.Runtime.CompilerServices.AsyncStateMachineAttribute"))
                {
                    found.Add(new Violation("async-void", where));
                }
            }
        }
        return found;
    }

    private static bool IsTaskLike(Type t)
    {
        var name = t.IsGenericType ? t.GetGenericTypeDefinition().FullName : t.FullName;
        return name is "System.Threading.Tasks.Task" or "System.Threading.Tasks.Task`1"
            or "System.Threading.Tasks.ValueTask" or "System.Threading.Tasks.ValueTask`1";
    }

    // ---------- obsolete ----------

    public static IReadOnlyList<Violation> ObsoleteMessages(Assembly assembly, Func<Type, bool> include)
    {
        var found = new List<Violation>();
        foreach (var type in Types(assembly, include))
        {
            Check(type.GetCustomAttributesData(), type.FullName!, found);
            foreach (var m in type.GetMembers(Declared))
            {
                Check(m.GetCustomAttributesData(), type.FullName + "." + m.Name, found);
            }
        }
        return found;

        static void Check(IEnumerable<CustomAttributeData> data, string where, List<Violation> found)
        {
            var obsolete = data.FirstOrDefault(a => a.AttributeType.FullName == "System.ObsoleteAttribute");
            if (obsolete == null)
            {
                return;
            }
            var args = obsolete.ConstructorArguments;
            if (args.Count == 0 || string.IsNullOrWhiteSpace(args[0].Value as string))
            {
                found.Add(new Violation("obsolete-message", where + " is [Obsolete] without a message"));
            }
            if (args.Count > 1 && args[1].Value is true)
            {
                found.Add(new Violation("obsolete-error", where + " is [Obsolete(error: true)]; policy is a warning with a working mapping"));
            }
        }
    }

    // ---------- IBugsee mirrors Bugsee ----------

    public static IReadOnlyList<Violation> Mirror(Type staticType, Type interfaceType)
    {
        var left = Signatures(staticType, BindingFlags.Static).Except(StaticOnlySignatures(staticType)).ToHashSet();
        var right = Signatures(interfaceType, BindingFlags.Instance).ToHashSet();
        var found = new List<Violation>();
        foreach (var s in left.Except(right).OrderBy(x => x, StringComparer.Ordinal))
        {
            found.Add(new Violation("mirror", s + " is on " + staticType.Name + " but not on " + interfaceType.Name));
        }
        foreach (var s in right.Except(left).OrderBy(x => x, StringComparer.Ordinal))
        {
            found.Add(new Violation("mirror", s + " is on " + interfaceType.Name + " but not on " + staticType.Name));
        }
        return found;
    }

    private static IEnumerable<string> StaticOnlySignatures(Type t) =>
        Signatures(t, BindingFlags.Static).Where(s => StaticOnly.Any(n => s.Contains(" " + n + "(") || s.Contains(" " + n + " ") || s.EndsWith(" " + n, StringComparison.Ordinal)));

    private static IEnumerable<string> Signatures(Type t, BindingFlags scope)
    {
        var flags = BindingFlags.Public | BindingFlags.DeclaredOnly | scope;
        foreach (var m in t.GetMethods(flags).Where(m => !m.IsSpecialName))
        {
            yield return "method " + m.Name + "(" + string.Join(",", m.GetParameters().Select(p => p.ParameterType.ToString())) + ")->" + m.ReturnType;
        }
        foreach (var p in t.GetProperties(flags))
        {
            yield return "property " + p.Name + "->" + p.PropertyType + (p.GetMethod != null ? " get" : string.Empty) + (p.SetMethod != null ? " set" : string.Empty);
        }
        foreach (var e in t.GetEvents(flags))
        {
            yield return "event " + e.Name + "->" + e.EventHandlerType;
        }
    }

    // ---------- parity across target frameworks ----------

    public static IReadOnlyDictionary<string, IReadOnlyCollection<string>> Surface(Assembly assembly, Func<Type, bool> include)
    {
        var result = new Dictionary<string, IReadOnlyCollection<string>>(StringComparer.Ordinal);
        foreach (var type in Types(assembly, include))
        {
            var members = new SortedSet<string>(StringComparer.Ordinal);
            const BindingFlags flags = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
            foreach (var c in type.GetConstructors(flags))
            {
                members.Add("ctor(" + string.Join(",", c.GetParameters().Select(p => p.ParameterType.ToString())) + ")");
            }
            foreach (var m in type.GetMethods(flags))
            {
                members.Add(m.Name + "(" + string.Join(",", m.GetParameters().Select(p => p.ParameterType.ToString())) + ")->" + m.ReturnType);
            }
            foreach (var p in type.GetProperties(flags))
            {
                members.Add("property " + p.Name + "->" + p.PropertyType);
            }
            foreach (var f in type.GetFields(flags))
            {
                members.Add("field " + f.Name + "->" + f.FieldType);
            }
            foreach (var e in type.GetEvents(flags))
            {
                members.Add("event " + e.Name + "->" + e.EventHandlerType);
            }
            result[type.FullName!] = members;
        }
        return result;
    }

    private static bool IsPlatformType(string typeName) => typeName.StartsWith("BugseePlugin.Platforms.", StringComparison.Ordinal);

    public static IReadOnlyList<Violation> Parity(
        IReadOnlyDictionary<string, IReadOnlyCollection<string>> left, string leftName,
        IReadOnlyDictionary<string, IReadOnlyCollection<string>> right, string rightName)
    {
        var found = new List<Violation>();
        foreach (var type in left.Keys.Union(right.Keys).Where(t => !IsPlatformType(t)).OrderBy(t => t, StringComparer.Ordinal))
        {
            var inLeft = left.TryGetValue(type, out var l);
            var inRight = right.TryGetValue(type, out var r);
            if (!inLeft || !inRight)
            {
                found.Add(new Violation("parity", type + " exists only in " + (inLeft ? leftName : rightName)));
                continue;
            }
            foreach (var m in l!.Except(r!))
            {
                found.Add(new Violation("parity", type + ": " + m + " exists only in " + leftName));
            }
            foreach (var m in r!.Except(l!))
            {
                found.Add(new Violation("parity", type + ": " + m + " exists only in " + rightName));
            }
        }
        return found;
    }
}
