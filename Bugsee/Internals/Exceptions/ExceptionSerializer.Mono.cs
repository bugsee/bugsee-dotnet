using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;

namespace BugseePlugin.Internals.Exceptions
{
    internal sealed class ExceptionSerializerMono
    {
        // Stack frame has the following format
        // '  at Full.Method.Name (Type arg1) [IL offset] in /path/to/file/with/code:lineNumber
        //
        // NOTES:
        // 1. IL offset can be unavailable (in AOT mode), so there will be native offset instead
        // in the following format "<0x000000 - 0xffffff>
        // 2. File name and line number is not available in Release builds and are encoded as
        // long hex string with zero line number. We are using deciphering in Worker for such
        // cases.

        private static readonly Regex stackFrameRgx = new Regex(@"\w*at (?<Method>.+) *(\[0x(?<IL>.+)\]|<0x.+ \+ 0x(?<NativeOffset>.+)>( (?<MethodIndex>\d+)|)) in (<(?<MVID>[^>#]+)(#(?<AOTID>[^>]+)|)>:0|)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex stackFrameMethodRgx = new Regex(@"\w*at (?<Method>.*) *(\[0x|\<0x)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex stackAsyncDelimRgx = new Regex(@"\s*---", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex extractMethodRgx = new Regex("^(?<FullType>.*)(?<Method>(?:(?:\\.)|(?:\\.<[^>]+>))(?:[^<>.]+))$", RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.Singleline);

        private static readonly Regex staticLambdaRegex = new Regex("[/\\.]+<>c[/\\.]+", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex nestingSeparatorsRegex = new Regex("[\\+/]+", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly char[] nestedTypesSeparators = new char[] { '/', '+' };

        private static readonly BindingFlags relaxedLookupBindingFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.IgnoreCase;


        internal static BugseeStackFrame[] GetFrames(Exception? ex)
        {
            if (ex == null)
            {
                return Array.Empty<BugseeStackFrame>();
            }

            //
            // .GetAssemblies() may contain assembly with a name "__callback_factory__"
            // which may throw an exception of type
            // "System.Reflection.ReflectionTypeLoadException" for that assembly when
            // GetTypes() is called.
            // ----- -----
            // Exception message: Type '__callback_factory__class__' is not finished
            //
            var assembliesList = AppDomain.CurrentDomain
                .GetAssemblies()
                .Where(asm => !asm.IsDynamic)
                .ToList();

            var rawStacktrace = ExceptionUtils.GetCleanStackTrace(ex);
            var rawFrames = rawStacktrace.Split('\n');
            var framesCount = rawFrames.Length;

            var bugseeFrames = new List<BugseeStackFrame>();
            foreach (var rawFrame in rawFrames)
            {
                var bugseeFrame = ExceptionSerializerMono.ParseFrame(rawFrame, assembliesList);
                if (bugseeFrame != null)
                {
                    bugseeFrames.Add(bugseeFrame);
                }
            }

            return bugseeFrames.ToArray();
        }

        private static BugseeStackFrame? ParseFrame(string frameLine, IEnumerable<Assembly> assembliesList)
        {
            if (stackAsyncDelimRgx.IsMatch(frameLine))
            {
                // Remove delimiters
                return null;
            }

            var bugseeFrame = InitBugseeFrame(frameLine);

            var match = stackFrameRgx.Match(frameLine);
            if (match != null)
            {
                var mvidMatchGroup = match.Groups["MVID"];
                if (mvidMatchGroup != null)
                {
                    bugseeFrame.mvid = mvidMatchGroup.Value;
                }

                var aotidMatchGroup = match.Groups["AOTID"];
                if (aotidMatchGroup != null)
                {
                    bugseeFrame.aotid = aotidMatchGroup.Value;
                }

                // Get offset
                var isILOffset = !string.IsNullOrEmpty(match.Groups["IL"].Value);
                var offsetVarName = (isILOffset) ? "IL" : "NativeOffset";
                var offsetValue = 0;

                if (int.TryParse(match.Groups[offsetVarName].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out offsetValue))
                {
                    if (isILOffset)
                    {
                        bugseeFrame.il_offset = offsetValue;
                    }
                    else
                    {
                        bugseeFrame.native_offset = offsetValue;
                    }
                }

                string? fullTypeName, methodSignature;
                if (!TryParseFrameData(frameLine, out fullTypeName, out methodSignature))
                {
                    // Failed to parse frame. Return as is.
                    return bugseeFrame;
                }

                var frameType = LookupType(fullTypeName, ref bugseeFrame.mvid, assembliesList);
                if (frameType == null)
                {
                    return bugseeFrame;
                }

                // Is this user or system frame?
                bugseeFrame.user = !Utils.IsSystemType(frameType);

                // Find method and take its token.
                var frameMethod = LookupMethod(frameType, methodSignature);
                if (frameMethod != null)
                {
                    var asyncMethod = GetAsyncMethod(frameMethod);
                    if (asyncMethod != null)
                    {
                        frameMethod = asyncMethod;
                    }

                    bugseeFrame.method_token = frameMethod.MetadataToken;

                    if (frameType != frameMethod.DeclaringType)
                    {
                        // In case of extension methods, declaring type
                        // may vary from the one method was used in
                        bugseeFrame.user = !Utils.IsSystemType(frameMethod.DeclaringType);
                    }
                }
            }

            return bugseeFrame;
        }

        /// <summary>
        /// Checks whether specified method is async/await method and returns its
        /// non-async compiler generated MoveNext() method from nested type
        /// </summary>
        /// <param name="method"></param>
        /// <returns></returns>
        private static MethodBase? GetAsyncMethod(MethodBase method)
        {
            // In case of async/await frame we need to use .MoveNext()
            // method of the nested compiler-generated type.

            if (method.CustomAttributes != null)
            {
                var attributeData = method.CustomAttributes.FirstOrDefault(l =>
                   l.AttributeType.Name == "AsyncStateMachineAttribute" && l.AttributeType.Namespace == "System.Runtime.CompilerServices");

                if (attributeData != null && attributeData.ConstructorArguments != null)
                {
                    if (attributeData.ConstructorArguments.Any())
                    {
                        var ctorArg = attributeData.ConstructorArguments[0];
                        var asyncType = ctorArg.Value as TypeInfo;

                        if (asyncType != null && asyncType.DeclaredMethods != null)
                        {
                            return asyncType.DeclaredMethods.FirstOrDefault(m => m.Name == "MoveNext");
                        }
                    }
                }
            }

            return null;
        }

        private static BugseeStackFrame InitBugseeFrame(string frameLine)
        {
            var bugseeFrame = new BugseeStackFrame();
            bugseeFrame.trace = frameLine;

            return bugseeFrame;
        }

        private static Type? LookupType(string? fullTypeName, ref string strMvid, IEnumerable<Assembly> assembliesList)
        {
            Type? type = null;
            Guid? mvid = null;

            if (!string.IsNullOrEmpty(strMvid))
            {
                mvid = Guid.Parse(strMvid);
            }

            var nested = fullTypeName?.Split(nestedTypesSeparators);

            if (nested != null)
            {
                foreach (var ntype in nested)
                {
                    if (type == null)
                    {
                        type = LookupTypeInAssemblies(ntype, mvid, assembliesList);
                    }
                    else
                    {
                        var ntypes = type.GetNestedTypes(relaxedLookupBindingFlags);
                        if (ntypes != null)
                        {
                            type = ntypes.FirstOrDefault(t => t.Name == ntype);
                        }
                    }
                }
            }

            if (type != null && mvid == null && string.IsNullOrEmpty(strMvid))
            {
                strMvid = type.Module.ModuleVersionId.ToString("N");
            }

            return type;
        }

        private static Type? LookupTypeInAssemblies(string typeName, Guid? mvid, IEnumerable<Assembly> assembliesList)
        {
            // TODO: check whether lookup by MVID gives us correct results

            Type? result = null;

            try
            {
                if (mvid != null)
                {
                    var assembly = assembliesList.FirstOrDefault(a => a.ManifestModule.ModuleVersionId == mvid.Value);
                    if (assembly != null)
                    {
                        result = assembly.GetTypes().FirstOrDefault(t => CompareName(t, typeName));
                    }
                }

                if (result == null)
                {
                    assembliesList.Any(a =>
                    {
                        var foundType = a.GetTypes().FirstOrDefault(t => CompareName(t, typeName));

                        result = foundType;

                        return foundType != null;
                    });
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Failed to find type that corresponds to the name '{typeName}'. Error: {ex}");
            }

            return result;
        }

        private static MethodBase? LookupMethod(Type declaringType, string? methodSignature)
        {
            if (methodSignature != null)
            {
                try
                {
                    var parensStart = methodSignature.IndexOf('(');
                    var methodName = methodSignature.Substring(0, parensStart).TrimEnd();
                    var methodParameters = methodSignature.Substring(parensStart);

                    // first, check constructors
                    var constructor = declaringType.GetConstructors(relaxedLookupBindingFlags)
                                               .Where(m => CompareName(m, methodName) && CompareParameters(m.GetParameters(), methodParameters))
                                               .FirstOrDefault();
                    if (constructor != null)
                    {
                        return constructor;
                    }

                    // now, try to find method
                    var method = declaringType.GetMethods(relaxedLookupBindingFlags)
                                               .Where(m => CompareName(m, methodName) && CompareParameters(m.GetParameters(), methodParameters))
                                               .FirstOrDefault();
                    if (method != null)
                    {
                        return method;
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Failed to find method that corresponds to the signature '{methodSignature}'. Error: {ex}");
                }
            }

            return null;
        }

        public static bool TryParseFrameData(string line, out string? typeFullName, out string? methodSignature)
        {
            typeFullName = null;
            methodSignature = null;

            var match = stackFrameMethodRgx.Match(line);
            if (!match.Success)
            {
                return false;
            }

            var methodStr = match.Groups["Method"].Value.Trim();

            return ExtractMethodSignatures(methodStr, out typeFullName, out methodSignature);
        }

        private static bool ExtractMethodSignatures(string str, out string? typeFullName, out string? methodSignature)
        {
            /*
             * Possible variants:
             * at Some.Namespace.And.Type.Method (System.String)
             * at Some.Namespace.And.Type+NestedType.Method()
             * at Some.Namespace.And.Type+<>GenericType.Method()
             * at Some.Namespace.And.Type+<>GenericType.<.ctor>b__0_1()
             */

            var methodNameEnd = str.IndexOf('(');
            if (methodNameEnd == -1)
            {
                typeFullName = methodSignature = null;
                return false;
            }

            var typeAndMethodStr = str.Substring(0, methodNameEnd);
            var typeAndMethodMatch = extractMethodRgx.Match(typeAndMethodStr);

            if (typeAndMethodMatch.Success)
            {
                typeFullName = typeAndMethodMatch.Groups["FullType"].Value;
                methodSignature = typeAndMethodMatch.Groups["Method"].Value;

                // .ctor - instance constructor
                // .cctor - static constructor
                if (
                    methodSignature.Length > 0 &&
                    methodSignature[0] == '.' &&
                    !methodSignature.StartsWith(".ctor") &&
                    !methodSignature.StartsWith(".cctor")
                )
                {
                    // Note that constructor names start with a dot (.) and
                    // hence we must not strip it. Otherwise, we will not
                    // be able to properly match the the reference in
                    // stack frame (we will not find proper method/ctor in
                    // the target type, as it's named ".ctor" there
                    methodSignature = methodSignature.Substring(1);
                }

                if (typeFullName.EndsWith("."))
                {
                    // Adjustment for Type..ctor ()
                    typeFullName = typeFullName.Substring(0, typeFullName.Length - 1);
                }

                methodSignature += str.Substring(methodNameEnd);

                return true;
            }

            var typeNameEnd = str.LastIndexOf('.', methodNameEnd);
            if (typeNameEnd == -1)
            {
                typeFullName = methodSignature = null;
                return false;
            }

            // Adjustment for Type..ctor ()
            if (typeNameEnd > 0 && str[typeNameEnd - 1] == '.')
            {
                --typeNameEnd;
            }

            typeFullName = str.Substring(0, typeNameEnd);

            // Remove generic parameters
            typeFullName = Regex.Replace(typeFullName, @"\[[^\[\]]*\]$", "");
            typeFullName = Regex.Replace(typeFullName, @"\<[^\[\]]*\>$", "");

            methodSignature = str.Substring(typeNameEnd + 1);

            return true;
        }

        #region Frame formatting

        private static bool CompareName(Type type, string expected)
        {
            if (type.FullName == expected)
            {
                return true;
            }

            if (!type.ContainsGenericParameters)
            {
                return false;
            }

            if (!string.IsNullOrEmpty(type.Namespace))
            {
                if (!expected.StartsWith(type.Namespace))
                {
                    return false;
                }
            }

            // We have to call 'ToString()' here as FullName
            // does not include names of generic parameters.
            // Without such comparison, we will have to construct
            // original string ourselves which may lead to wrong
            // results if the way type name is construct changes
            if (type.ToString() == expected)
            {
                return true;
            }

            // As a last resort, try to strip out generics altogether. Doing
            // so, we increasing our chances to match proper type.
            // However, we do not strip them completely, instead, we leave
            // the generics count indicator (e.g. `1, `2, etc).
            var noGenericsType = RemoveGenerics(expected, '[', ']');
            if (noGenericsType == type.FullName)
            {
                return true;
            }

            return false;
        }

        private static bool CompareName(MethodInfo candidate, string expected)
        {
            if (candidate.Name == expected)
                return true;

            if (!candidate.ContainsGenericParameters)
                return false;

            var genStart = expected.IndexOf('[');
            if (genStart < 0)
            {
                genStart = expected.IndexOf('<');
            }

            if (genStart < 0)
            {
                return false;
            }

            if (candidate.Name != expected.Substring(0, genStart))
            {
                return false;
            }

            int arity = 1;
            for (int pos = genStart; pos < expected.Length; ++pos)
            {
                if (expected[pos] == ',')
                    ++arity;
            }

            return candidate.GetGenericArguments().Length == arity;
        }

        private static bool CompareName(ConstructorInfo candidate, string expected)
        {
            if (candidate.Name == expected)
                return true;

            if (!candidate.ContainsGenericParameters)
                return false;

            var genStart = expected.IndexOf('[');
            if (genStart < 0)
            {
                genStart = expected.IndexOf('<');
            }

            if (genStart < 0)
            {
                return false;
            }

            if (candidate.Name != expected.Substring(0, genStart))
            {
                return false;
            }

            int arity = 1;
            for (int pos = genStart; pos < expected.Length; ++pos)
            {
                if (expected[pos] == ',')
                    ++arity;
            }

            return candidate.GetGenericArguments().Length == arity;
        }

        private static string RemoveGenerics(string expected, char open, char close)
        {
            if (expected.IndexOf(open) < 0)
                return expected;

            var sb = new StringBuilder();
            for (int i = 0; i < expected.Length;)
            {
                int start = expected.IndexOf(open, i);
                int end = expected.IndexOf(close, i);
                if (start < 0 || end < 0)
                {
                    sb.Append(expected, i, expected.Length - i);
                    break;
                }

                bool is_ginst = false;
                for (int j = start + 1; j < end; ++j)
                {
                    if (expected[j] != ',')
                        is_ginst = true;
                }

                if (is_ginst) //discard the the generic args
                    sb.Append(expected, i, start - i);
                else //include array arity
                    sb.Append(expected, i, end + 1 - i);
                i = end + 1;

            }

            return sb.ToString();
        }

        private static bool CompareParameters(ParameterInfo[] candidate, string expected)
        {
            var builder = new StringBuilder();
            builder.Append("(");

            for (int i = 0; i < candidate.Length; i++)
            {
                var parameter = candidate[i];

                if (i > 0)
                    builder.Append(", ");

                // TODO: Find how to check sentinels
                //if (parameter.ParameterType.IsSentinel)
                //builder.Append("...,");

                var pt = parameter.ParameterType;
                FormatElementType(pt, builder);

                builder.Append(" ");
                builder.Append(parameter.Name);
            }

            builder.Append(")");

            if (builder.ToString() == RemoveGenerics(expected, '[', ']'))
                return true;

            //now try the compact runtime format.

            builder.Clear();

            builder.Append("(");

            for (int i = 0; i < candidate.Length; i++)
            {
                var parameter = candidate[i];
                if (i > 0)
                    builder.Append(",");

                // TODO: Find how to check sentinels
                //if (parameter.ParameterType.IsSentinel)
                //builder.Append("...,");

                var pt = parameter.ParameterType;

                RuntimeFormatElementType(pt, builder);
            }

            builder.Append(")");

            if (builder.ToString() == RemoveGenerics(expected, '<', '>'))
                return true;
            return false;

        }

        private static void RuntimeFormatElementType(Type? tr, StringBuilder builder)
        {
            if (tr == null)
                return;

            if (tr.IsByRef)
            {
                RuntimeFormatElementType(tr.GetElementType(), builder);
                builder.Append("&");
                return;
            }

            switch (Type.GetTypeCode(tr))
            {
                case TypeCode.Boolean:
                    builder.Append("bool");
                    break;
                case TypeCode.Char:
                    builder.Append("char");
                    break;
                case TypeCode.SByte:
                    builder.Append("sbyte");
                    break;
                case TypeCode.Byte:
                    builder.Append("byte");
                    break;
                case TypeCode.Int16:
                    builder.Append("int16");
                    break;
                case TypeCode.UInt16:
                    builder.Append("uint16");
                    break;
                case TypeCode.Int32:
                    builder.Append("int");
                    break;
                case TypeCode.UInt32:
                    builder.Append("uint");
                    break;
                case TypeCode.Int64:
                    builder.Append("long");
                    break;
                case TypeCode.UInt64:
                    builder.Append("ulong");
                    break;
                case TypeCode.Single:
                    builder.Append("single");
                    break;
                case TypeCode.Double:
                    builder.Append("double");
                    break;
                case TypeCode.Decimal:
                    builder.Append("decimal");
                    break;
                case TypeCode.DateTime:
                    builder.Append("datetime");
                    break;
                case TypeCode.String:
                    builder.Append("string");
                    break;
                default:
                    RuntimeFormatElementTypeCustom(tr, builder);
                    break;
            }


        }

        private static void RuntimeFormatElementTypeCustom(Type? tr, StringBuilder builder)
        {
            if (tr == null)
                return;

            if (tr.IsValueType || tr.IsClass || tr.IsGenericType)
            {
                FormatName(tr, builder, '/');
            }
            else if (tr.IsPointer)
            {
                builder.Append(tr.GetElementType());
                builder.Append("*");
            }
            else if (tr.IsArray)
            {
                RuntimeFormatElementType(tr.GetElementType(), builder);
                builder.Append("[");

                var rank = tr.GetArrayRank();

                for (int i = 0; i < rank - 1; ++i)
                    builder.Append(",");

                builder.Append("]");
            }
            else if (tr == typeof(IntPtr))
            {
                builder.Append("intptr");
            }
            else if (tr == typeof(UIntPtr))
            {
                builder.Append("uintptr");
            }
            else if (tr == typeof(void))
            {
                builder.Append("void");
            }
            else if (tr == typeof(Type))
            {
                builder.Append(tr.Name);
                builder.Append("_REF");
            }
            else if (tr == typeof(object))
            {
                builder.Append("object");
            }
            else
            {
                builder.Append("-unknown-");
            }

            // TODO: Deal with these
            //switch (tr.MetadataType)
            //{
            //    case MetadataType.Var:
            //    case MetadataType.MVar:
            //        builder.Append(tr.Name);
            //        builder.Append("_REF");
            //        break;
            //    case MetadataType.TypedByReference:
            //        builder.Append("typedbyref");
            //        break;
            //    case MetadataType.FunctionPointer:
            //        builder.Append("*()");
            //        break;
            //}
        }

        private static void FormatName(Type? tr, StringBuilder builder, char sep)
        {
            if (tr == null)
                return;

            if (!tr.IsGenericParameter && tr.IsNested && tr != typeof(Type))
            {
                FormatName(tr.DeclaringType, builder, sep);
                builder.Append(sep);
            }
            else if (!tr.IsGenericParameter && !string.IsNullOrEmpty(tr.Namespace))
            {
                builder.Append(tr.Namespace);
                builder.Append(".");
            }

            builder.Append(tr.Name);
        }

        private static void FormatElementType(Type? tr, StringBuilder builder)
        {
            if (tr == null)
                return;

            if (tr.IsByRef)
            {
                FormatElementType(tr.GetElementType(), builder);
                builder.Append("&");
                return;
            }

            if (tr.IsArray)
            {
                FormatElementType(tr.GetElementType(), builder);
                builder.Append("[");

                var rank = tr.GetArrayRank();
                for (int ii = 0; ii < rank - 1; ++ii)
                {
                    builder.Append(",");
                }

                builder.Append("]");
                return;
            }

            FormatName(tr, builder, '+');
        }

        #endregion
    }
}

