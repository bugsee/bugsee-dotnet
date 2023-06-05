using System;
using System.Linq;
using System.Reflection;

namespace BugseePlugin.Internals
{
    internal partial class Reflection
    {
        private static readonly BindingFlags internalFlags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Static;

        internal static Type? GetPrivateFieldType(object instance, string name)
        {
            if (string.IsNullOrEmpty(name) || (instance == null))
            {
                return null;
            }

            return GetPrivateFieldType(instance.GetType(), name);
        }

        internal static Type? GetPrivateFieldType(Type instanceType, string name)
        {
            if (string.IsNullOrEmpty(name) || (instanceType == null))
            {
                return null;
            }

            var fieldInfo = instanceType.GetField(name, internalFlags);

            if (fieldInfo != null)
            {
                return fieldInfo.FieldType;
            }

            var propInfo = instanceType.GetProperty(name, internalFlags);
            if (propInfo != null)
            {
                return propInfo.PropertyType;
            }

            return null;
        }

        internal static void SetPrivateField(object instance, string name, object value)
        {
            if (string.IsNullOrEmpty(name) || (instance == null))
            {
                return;
            }

            var type = instance.GetType();

            var fieldInfo = LookupField(type, name);
            if (fieldInfo != null)
            {
                fieldInfo.SetValue(instance, value);
                return;
            }

            var propInfo = LookupProperty(type, name);
            if (propInfo != null)
            {
                propInfo.SetValue(instance, value);
            }
        }

        internal static T? GetPrivateField<T>(object? instance, string? name, T? defaultValue)
        {
            if (name == null || instance == null)
            {
                return defaultValue;
            }

            var type = instance.GetType();

            var fieldInfo = LookupField(type, name);
            if (fieldInfo != null)
            {
                return (T?)fieldInfo.GetValue(instance);
            }

            var propInfo = LookupProperty(type, name);
            if (propInfo != null)
            {
                return (T?)propInfo.GetValue(instance);
            }

            return defaultValue;
        }

        private static FieldInfo? LookupField(Type? type, string? name)
        {
            if (type != null && name != null)
            {
                var fieldInfo = type.GetField(name, internalFlags);

                if (fieldInfo != null)
                {
                    return fieldInfo;
                }

                var baseType = type.BaseType;

                while (baseType != null)
                {
                    fieldInfo = baseType.GetField(name, internalFlags);

                    if (fieldInfo != null)
                    {
                        return fieldInfo;
                    }

                    baseType = baseType.BaseType;
                }
            }

            return null;
        }

        private static PropertyInfo? LookupProperty(Type? type, string? name)
        {
            if (type != null && name != null)
            {
                var propInfo = type.GetProperty(name, internalFlags);

                if (propInfo != null)
                {
                    return propInfo;
                }

                var baseType = type.BaseType;

                while (baseType != null)
                {
                    propInfo = baseType.GetProperty(name, internalFlags);

                    if (propInfo != null)
                    {
                        return propInfo;
                    }

                    baseType = baseType.BaseType;
                }
            }

            return null;
        }

        private static MethodInfo? LookupMethod(Type? type, string? name)
        {
            if (type != null && name != null)
            {
                MethodInfo? result = type?.GetMethod(name, internalFlags);
                if (result != null)
                    return result;

                var baseType = type?.BaseType;
                while (baseType != null)
                {
                    result = baseType?.GetMethod(name, internalFlags);

                    if (result != null)
                        return result;

                    baseType = baseType?.BaseType;
                }
            }

            return null;
        }

        internal static object? InvokePrivateMethod(object instance, string name, params object[] parameters)
        {
            if (string.IsNullOrEmpty(name) || (instance == null))
            {
                return null;
            }

            var type = instance.GetType();
            var methodInfo = LookupMethod(type, name);

            if (methodInfo != null)
            {
                return methodInfo.Invoke(instance, parameters);
            }

            return null;
        }

        internal static object? InvokePrivateMethodWithOutValue(object instance, string name, out object? outValue, params object[] parameters)
        {
            outValue = null;

            if (string.IsNullOrEmpty(name) || (instance == null))
            {
                return null;
            }

            var type = instance.GetType();
            var methodInfo = type.GetMethod(name, internalFlags);

            if (methodInfo != null)
            {
                var result = methodInfo.Invoke(instance, parameters);
                outValue = parameters.Last();
            }

            return null;
        }

        internal static object? InvokePrivateMethod(Type instanceType, string name, params object[] parameters)
        {
            var methodInfo = instanceType.GetMethod(name, internalFlags);

            if (methodInfo != null)
            {
                return methodInfo.Invoke(instanceType, parameters);
            }

            return null;
        }
    }
}
