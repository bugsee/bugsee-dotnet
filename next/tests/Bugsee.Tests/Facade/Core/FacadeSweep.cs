using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;

namespace BugseePlugin.Tests.Facade.Core;

internal sealed record SweepResult(int Invoked, IReadOnlyList<string> Failures);

/// <summary>
/// Invokes every public method and property getter of <paramref name="type"/> by reflection with null for reference
/// types and default for value types (setters too, but they are not counted), awaits returned tasks, and reports
/// whatever escaped: a thrown exception, a faulted or canceled task, a task that never completes. Failure text carries
/// the member and the exception CLASS only.
/// </summary>
internal static class FacadeSweep
{
    private static readonly TimeSpan TaskBudget = TimeSpan.FromSeconds(5);

    public static SweepResult Run(Type type, object? instance)
    {
        var failures = new List<string>();
        var invoked = 0;
        var scope = BindingFlags.Public | BindingFlags.DeclaredOnly | (instance == null ? BindingFlags.Static : BindingFlags.Instance);

        foreach (var method in type.GetMethods(scope))
        {
            var counted = !method.IsSpecialName || method.Name.StartsWith("get_", StringComparison.Ordinal);
            var isSetter = method.Name.StartsWith("set_", StringComparison.Ordinal);
            if (!counted && !isSetter)
            {
                continue;
            }

            if (counted)
            {
                invoked++;
            }
            Invoke(type, method, instance, failures);
        }
        return new SweepResult(invoked, failures);
    }

    private static void Invoke(Type type, MethodInfo method, object? instance, List<string> failures)
    {
        var where = type.Name + "." + method.Name;
        try
        {
            var target = method.ContainsGenericParameters
                ? method.MakeGenericMethod(method.GetGenericArguments().Select(_ => typeof(object)).ToArray())
                : method;
            var args = target.GetParameters().Select(p => DefaultFor(p.ParameterType)).ToArray();
            var result = target.Invoke(instance, args);
            Await(result, where, failures);
        }
        catch (TargetInvocationException ex)
        {
            failures.Add(where + " threw " + (ex.InnerException ?? ex).GetType().Name);
        }
        catch (Exception ex)
        {
            failures.Add(where + " could not be swept (" + ex.GetType().Name + ")");
        }
    }

    private static object? DefaultFor(Type t)
    {
        if (t.IsByRef)
        {
            t = t.GetElementType()!;
        }
        return t.IsValueType ? Activator.CreateInstance(t) : null;
    }

    private static void Await(object? result, string where, List<string> failures)
    {
        if (result == null)
        {
            return;
        }
        Task? task = result as Task;
        if (task == null && result.GetType().FullName?.StartsWith("System.Threading.Tasks.ValueTask", StringComparison.Ordinal) == true)
        {
            task = (Task?)result.GetType().GetMethod("AsTask")!.Invoke(result, null);
        }
        if (task == null)
        {
            return;
        }
        if (!task.Wait(TaskBudget, default))
        {
            failures.Add(where + " returned a task that did not complete");
        }
        else if (task.IsFaulted)
        {
            failures.Add(where + " returned a faulted task (" + task.Exception!.GetBaseException().GetType().Name + ")");
        }
        else if (task.IsCanceled)
        {
            failures.Add(where + " returned a canceled task");
        }
    }
}
