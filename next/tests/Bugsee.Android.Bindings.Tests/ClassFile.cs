using System;
using System.Collections.Generic;
using System.Text;

namespace BugseePlugin.Bindings.Android.Tests;

/// <summary>Just enough of the JVM class file format to read a static final String constant, so a value the SDK defines
/// is read from the SDK instead of being typed in a test.</summary>
internal static class ClassFile
{
    /// <summary>Names of the enum constants (ACC_ENUM fields) declared by the class, in declaration order.</summary>
    public static string[] EnumConstantNames(byte[] c)
    {
        int p = 8;
        int U2() { int v = (c[p] << 8) | c[p + 1]; p += 2; return v; }
        int U4() { int v = (c[p] << 24) | (c[p + 1] << 16) | (c[p + 2] << 8) | c[p + 3]; p += 4; return v; }
        int count = U2();
        var utf8 = new Dictionary<int, string>();
        for (int i = 1; i < count; i++)
        {
            int tag = c[p++];
            switch (tag)
            {
                case 1: { int len = U2(); utf8[i] = Encoding.UTF8.GetString(c, p, len); p += len; break; }
                case 8: case 7: case 16: case 19: case 20: p += 2; break;
                case 3: case 4: case 9: case 10: case 11: case 12: case 17: case 18: p += 4; break;
                case 5: case 6: p += 8; i++; break;
                case 15: p += 3; break;
                default: throw new InvalidOperationException("constant pool tag " + tag);
            }
        }
        p += 6;
        int interfaces = U2(); p += interfaces * 2;
        int fields = U2();
        var names = new List<string>();
        for (int f = 0; f < fields; f++)
        {
            int access = U2();
            string name = utf8[U2()];
            p += 2;
            int attrs = U2();
            for (int a = 0; a < attrs; a++) { p += 2; int len = U4(); p += len; }
            if ((access & 0x4000) != 0) names.Add(name);
        }
        return names.ToArray();
    }

    public static string StringConstant(byte[] c, string fieldName)
    {
        int p = 8;
        int U2() { int v = (c[p] << 8) | c[p + 1]; p += 2; return v; }
        int U4() { int v = (c[p] << 24) | (c[p + 1] << 16) | (c[p + 2] << 8) | c[p + 3]; p += 4; return v; }
        int count = U2();
        var utf8 = new Dictionary<int, string>();
        var strings = new Dictionary<int, int>();
        for (int i = 1; i < count; i++)
        {
            int tag = c[p++];
            switch (tag)
            {
                case 1: { int len = U2(); utf8[i] = Encoding.UTF8.GetString(c, p, len); p += len; break; }
                case 8: strings[i] = U2(); break;
                case 3: case 4: case 9: case 10: case 11: case 12: case 17: case 18: p += 4; break;
                case 5: case 6: p += 8; i++; break;
                case 7: case 16: case 19: case 20: p += 2; break;
                case 15: p += 3; break;
                default: throw new InvalidOperationException("constant pool tag " + tag);
            }
        }
        p += 6; // access, this, super
        int interfaces = U2(); p += interfaces * 2;
        int fields = U2();
        for (int f = 0; f < fields; f++)
        {
            p += 2;
            string name = utf8[U2()];
            p += 2;
            int attrs = U2();
            for (int a = 0; a < attrs; a++)
            {
                string attrName = utf8[U2()];
                int len = U4();
                if (name == fieldName && attrName == "ConstantValue")
                {
                    int idx = (c[p] << 8) | c[p + 1];
                    return utf8[strings[idx]];
                }
                p += len;
            }
        }
        throw new KeyNotFoundException(fieldName + " has no string constant");
    }
}
