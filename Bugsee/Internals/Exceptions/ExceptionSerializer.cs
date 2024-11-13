using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Linq;
using System.Text.RegularExpressions;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Diagnostics;

namespace BugseePlugin.Internals.Exceptions
{
    internal sealed class ExceptionSerializer
    {
        // .NET Native AOT resources:
        // https://github.com/dotnet/runtime/blob/main/src/coreclr/nativeaot/System.Private.CoreLib/src/System/Diagnostics/StackTrace.NativeAot.cs
        // https://github.com/dotnet/runtime/blob/main/src/coreclr/nativeaot/System.Private.CoreLib/src/System/Diagnostics/StackFrame.NativeAot.cs#L159
        // https://github.com/dotnet/runtime/blob/254230253da143a082f47cfaf8711627c0bf2faf/src/coreclr/nativeaot/System.Private.CoreLib/src/Internal/DeveloperExperience/DeveloperExperience.cs#L42
        // https://github.com/dotnet/runtime/blob/main/src/coreclr/nativeaot/System.Private.CoreLib/src/System/Exception.NativeAot.cs#L45

        private static readonly Regex staticLambdaRegex =
            new Regex("[/\\.]+<>c[/\\.]+", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex nestingSeparatorsRegex =
            new Regex("[\\+/]+", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex nativeAOTInfoRegex =
            new Regex(@"^(.+)\.([^.]+\(.*\)) ?\+ ?0x", RegexOptions.Compiled | RegexOptions.CultureInvariant);
        private static readonly BindingFlags relaxedLookupBindingFlags =
            BindingFlags.Public | BindingFlags.NonPublic |
            BindingFlags.Instance | BindingFlags.Static |
            BindingFlags.IgnoreCase | BindingFlags.DeclaredOnly;
        private static readonly char[] nestedTypesSeparators =
            new char[] { '/', '+' };


        public static string SerializeException(Exception ex)
        {
            var bugseeException = TransformException(ex);
            return SerializeExcepionInternal(bugseeException);
        }


        private static string CleanFullName(string methodName, bool simpleClean)
        {
            // Here we perform replacements to align the full member name with the one
            // created by the runtime when cunstructing the stack trace

            if (!simpleClean)
            {
                // In some cases, static lambda is stripped from the full
                // method name. Hence, we emulate such state by stripping
                // it from the full member name
                methodName = staticLambdaRegex.Replace(methodName, ".");
            }

            // Replace all nesting separators with dot (.) for consistency
            methodName = nestingSeparatorsRegex.Replace(methodName, ".");

            return methodName;
        }

        private static string GetCleanMemberName(MethodBase member, bool includeGenericParams = false)
        {
            var memberName = member.Name;

            if (includeGenericParams && member is MethodInfo mi)
            {
                try
                {
                    // GetGenericMethodDefinition() returns the MethodInfo instance
                    // containing the original information about the method (e.g.
                    // names and type references for generics, not actual runtime
                    // types).
                    var def = mi.IsGenericMethod ? mi.GetGenericMethodDefinition() : mi;
                    var genericArguments = def?.GetGenericArguments();
                    if (genericArguments != null)
                    {
                        var genericParamsStr = string.Join(",", genericArguments.Select(gp => gp.Name));
                        if (!string.IsNullOrEmpty(genericParamsStr))
                        {
                            memberName = $"{memberName}[{genericParamsStr}]";
                        }
                    }
                }
                catch (Exception) { }
            }

            return memberName;
        }

        private static string GetTypeFullName(Type? type)
        {
            string? fullName = null;

            if (type == null)
                return fullName ?? "";

            if (type.IsGenericType && !type.IsGenericTypeDefinition)
            {
                var typeDef = type.GetGenericTypeDefinition();
                if (typeDef != null)
                {
                    fullName = typeDef.FullName;
                }
            }

            if (type.IsGenericTypeDefinition)
            {
                fullName = type.FullName;
            }

            if (type.IsGenericParameter)
            {
                fullName = type.Name;
            }

            if (string.IsNullOrEmpty(fullName))
            {
                try
                {
                    fullName = "";
                    var currentType = type;
                    while (currentType != null)
                    {
                        var dot = fullName == "" ? "" : ".";
                        var typeName = currentType.Name;
                        var ns = currentType.DeclaringType == null ? (string.IsNullOrEmpty(currentType.Namespace) ? "" : $"{currentType.Namespace}.") : "";

                        if (!string.IsNullOrEmpty(ns) || !string.IsNullOrEmpty(typeName))
                        {
                            fullName = $"{ns}{typeName}{dot}{fullName}";
                        }

                        currentType = currentType.DeclaringType;
                    }
                }
                catch (Exception)
                {
                    fullName = type.FullName ?? type.Name ?? "";
                }
            }

            return fullName ?? "";
        }

        private static string GetAnonymousParameterString(ParameterInfo? parameter)
        {
            // Use "j__" for anonymous type parameters,
            // as defined in https://github.com/dotnet/roslyn/blob/master/src/Compilers/CSharp/Portable/Symbols/Synthesized/GeneratedNameKind.cs
            //
            // Deprecated_AnonymousTypeTypeParameter = 'j',
            //

            if (parameter == null)
                return "";

            var type = parameter?.ParameterType;
            if (type == null)
                return "";

            var names = type?.GetProperties()?.Select(p => $"<{p.Name}>j__TPar");
            var fieldsString = (names == null) ? "" : string.Join(",", names);

            return $"{type?.Name}[{fieldsString}] {parameter?.Name}";
        }

        private static string GetMethodParametersString(MethodBase method)
        {
            ParameterInfo[]? parameters = null;

            if (method is MethodInfo mi)
            {
                try
                {
                    var methodDef = mi.IsGenericMethod ? mi.GetGenericMethodDefinition() : mi;
                    if (methodDef != null)
                    {
                        var declaringType = methodDef.DeclaringType;
                        if (declaringType != null)
                        {
                            var methodToken = method.MetadataToken;
                            var genericTypeDef = declaringType.IsGenericType ? declaringType.GetGenericTypeDefinition() : declaringType;
                            var memberDef = genericTypeDef?.GetMethods(relaxedLookupBindingFlags)?.FirstOrDefault(m => m?.MetadataToken == methodToken);
                            parameters = memberDef?.GetParameters() ?? methodDef.GetParameters();
                        }
                    }
                }
                catch (Exception) { }
            }

            parameters = parameters ?? method.GetParameters();

            var names = parameters?.Select(p =>
            {
                var typeFullName = p.ParameterType?.FullName;
                if (typeFullName != null && typeFullName.Contains("f__AnonymousType"))
                {
                    return GetAnonymousParameterString(p);
                }

                return $"{GetTypeFullName(p.ParameterType)} {p.Name}";
            });

            return (names != null) ? string.Join(", ", names) : "";
        }

        private static IEnumerable<string> GetMethodSignatures(MethodBase method)
        {
            var signatures = new List<string>();

            var paramsStr = GetMethodParametersString(method);
            var fullMethodName = $"{GetTypeFullName(method.DeclaringType)}.{GetCleanMemberName(method, true)}";

            var signature1 = $"{CleanFullName(fullMethodName, true)} ({paramsStr})";
            var signature2 = $"{CleanFullName(fullMethodName, false)} ({paramsStr})";

            signatures.Add(signature1);

            if (!signatures.Contains(signature2))
            {
                signatures.Add(signature2);
            }

            return signatures;
        }

        private static BugseeStackFrame? StackFrameToBugseeFrame(StackFrame? frame)
        {
            if (frame == null)
            {
                return null;
            }

            var bugseeFrame = new BugseeStackFrame();

            bugseeFrame.trace = (frame?.ToString() ?? "").TrimEnd('\n', '\r', ' ');
            bugseeFrame.il_offset = frame?.GetILOffset() ?? -1;
            bugseeFrame.native_offset = frame?.GetNativeOffset() ?? -1;

            if (frame != null && frame.HasNativeImage())
            {
                // Interface pointer to the start of the native code for
                // the method that is being executed.
                bugseeFrame.native_ip = frame?.GetNativeIP().ToInt64();

                // Pointer to the base address of the native image that
                // this stack frame is executing
                bugseeFrame.image_address = frame?.GetNativeImageBase().ToInt64();
            }

            var fileName = frame?.GetFileName();
            if (fileName != null)
            {
                bugseeFrame.data = new BugseeStackFrameData
                {
                    source = fileName,
                    line = frame?.GetFileLineNumber() ?? 0
                };
            }

            // Method can be null if Native AOT is being used. In this case,
            // the original code is compliled into native binary and there is no
            // enough information to get the reflection data for the method.
            var method = frame?.GetMethod();
            if (method != null)
            {
                // Reset trace to re-fill below
                bugseeFrame.trace = "";

                var frameType = method.DeclaringType;

                // get correct frame trace
                var methodTrace = frame?.ToString() ?? "";
                var methodSignatures = GetMethodSignatures(method);
                if (methodSignatures != null)
                {
                    bugseeFrame.trace = methodSignatures.First();
                    if (methodSignatures.Count() > 1)
                    {
                        bugseeFrame.trace_alt = methodSignatures.Last();
                    }
                }

                // we're using Ben.Dmystifier here to get the human readable
                // variant for the current frame
                var resolvedMethod = System.Diagnostics.EnhancedStackTrace.GetMethodDisplayString(method);
                if (resolvedMethod != null)
                {
                    bugseeFrame.trace_alt = resolvedMethod.ToString();
                }

                bugseeFrame.trace = string.IsNullOrEmpty(bugseeFrame.trace) ? methodTrace : bugseeFrame.trace;
                bugseeFrame.user = !Utils.IsSystemType(frameType);
                bugseeFrame.mvid = frameType?.Assembly?.ManifestModule?.ModuleVersionId.ToString("N") ?? "";
                bugseeFrame.module = method.Module?.Name;

                if (method is MethodInfo mi)
                {
                    try
                    {
                        var funcPointer = mi.MethodHandle.GetFunctionPointer();
                        // store pointer as unsigned long
                        bugseeFrame.addr = (ulong)(funcPointer.ToInt64());
                    }
                    catch (Exception) { }
                }
            }

            return bugseeFrame;
        }

        private static List<BugseeStackFrame>? ParseDotnetFrames(StackTrace trace, Exception ex, bool enhanced)
        {
            try
            {                
                IList<StackFrame> frames = enhanced
                    ? (IList<StackFrame>)EnhancedStackTrace.GetFrames(trace)
                    : trace.GetFrames();

                var bugseeFrames = new List<BugseeStackFrame>();

                var isFirstFrame = true;
                foreach (var frame in frames)
                {
                    var bugseeFrame = StackFrameToBugseeFrame(frame);
                    if (bugseeFrame == null)
                        continue;

                    if (isFirstFrame)
                    {
                        // if top frame is ours, hide it
                        bugseeFrame.hidden = frame.GetMethod()?.DeclaringType?.AssemblyQualifiedName?.StartsWith("Bugsee") ?? false;
                    }

                    bugseeFrames.Add(bugseeFrame);

                    isFirstFrame = false;
                }

                return bugseeFrames;
            }
            catch (Exception)
            {
                //Console.WriteLine($"{e.Message}");
            }

            return null;
        }

        private static bool FillFrames(ref BugseeException bugseeException, Exception ex)
        {
            try
            {
                var trace = new StackTrace(ex, true);
                bugseeException.frames = ParseDotnetFrames(trace, ex, false)?.ToArray();
                bugseeException.frames_alt = ParseDotnetFrames(trace, ex, true)?.ToArray();
            }
            catch (Exception) { }

            // fallback to alternative stack, if we failed to fill default one
            bugseeException.frames = bugseeException.frames ?? bugseeException.frames_alt;

            return bugseeException.frames != null;
        }

        private static BugseeException TransformException(Exception ex)
        {
            if (ex is AggregateException aggregateException)
            {
                return TransformAggregateException(aggregateException);
            }

            // TODO: check whether .NETCore and Mono differ in StackTrace instantiation
            // var isNetCore = Runtime.Environment.CurrentRuntime.IsNetCore();

            var rawStacktrace = ExceptionUtils.GetCleanStackTrace(ex);

            var bugseeException = new BugseeException();
            bugseeException.name = ex.GetType()?.FullName ?? "Exception";
            bugseeException.reason = ex.Message;
            bugseeException.original_stack_trace = rawStacktrace;

            // Try getting .NET frames first
            if (!FillFrames(ref bugseeException, ex))
            {
                // If getting .NET frames fails, fallback to manual parsing
                bugseeException.frames = ExceptionSerializerMono.GetFrames(ex);
            }

            var thisSignature = ExceptionUtils.CalculateHashForException(bugseeException);

            if (ex.InnerException != null)
            {
                bugseeException.inner = TransformException(ex.InnerException);
                if (!string.IsNullOrEmpty(bugseeException.inner?.signature))
                {
                    thisSignature = ExceptionUtils.HashString(thisSignature + (bugseeException.inner?.signature ?? ""));
                }
            }

            bugseeException.signature = thisSignature;
            bugseeException.mvid = ExceptionUtils.GetTargetMvid();

            if ((ex.Data != null) && ex.Data.Count > 0)
            {
                bugseeException.user_info = Utils.SerializeToString(ex.Data);
            }

            return bugseeException;
        }

        private static BugseeException TransformAggregateException(AggregateException e)
        {
            var bugseeException = new BugseeException();
            var innerCount = e.InnerExceptions.Count;
            var innerBugseeExceptions = new BugseeException[innerCount];

            for (int i = 0; i < innerCount; ++i)
            {
                var transformedException = TransformException(e.InnerExceptions[i]);
                if (transformedException != null)
                {
                    innerBugseeExceptions[i] = transformedException;
                }
            }

            bugseeException.inners = innerBugseeExceptions;
            bugseeException.signature = ExceptionUtils.HashString(string.Join("", innerBugseeExceptions.Select(ex => ex.signature)));

            return bugseeException;
        }


        private static string SerializeExcepionInternal(BugseeException exception)
        {
            var sourceGenOptions = new JsonSerializerOptions
            {
                // Line below does not work on .NET < 8.0, hence we work around it
                // by creating options and passing them to the context
                // -----------------------------------------------------------------
                // TypeInfoResolver = BugseeExceptionSourceGenerationContext.Default
                // -----------------------------------------------------------------

                IncludeFields = true,
            };

            var context = new BugseeExceptionSourceGenerationContext(sourceGenOptions);

            return JsonSerializer.Serialize(exception, typeof(BugseeException), context);
        }
    }

    [JsonSourceGenerationOptions(WriteIndented = true)]
    [JsonSerializable(typeof(BugseeException))]
    [JsonSerializable(typeof(BugseeStackFrame))]
    [JsonSerializable(typeof(BugseeStackFrameData))]
    [JsonSerializable(typeof(int))]
    [JsonSerializable(typeof(string))]
    [JsonSerializable(typeof(bool))]
    [JsonSerializable(typeof(ulong))]
    [JsonSerializable(typeof(long))]
    internal partial class BugseeExceptionSourceGenerationContext : JsonSerializerContext
    {
    }
}