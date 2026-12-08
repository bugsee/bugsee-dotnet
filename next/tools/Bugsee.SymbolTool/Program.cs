using System;
using Bugsee.Build;

namespace Bugsee.Tools;

internal static class Program
{
    private static int Main(string[] args) => Bugsee.Build.SymbolTool.Run(args, Console.Out, Console.Error);
}
