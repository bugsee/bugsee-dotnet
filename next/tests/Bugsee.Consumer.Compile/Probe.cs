// The customer's own code: a different namespace than the library's, one "using BugseePlugin;" and the short type name
// "Bugsee". If ANY assembly the package ships has a namespace whose first segment is "Bugsee", the type name below
// resolves to that namespace instead and this file stops compiling (CS0234), which is the break this gate exists for.
using BugseePlugin;

namespace MyApp
{
    internal static class CoreProbe
    {
        internal static void Run()
        {
            bool supported = Bugsee.IsSupported;
            IBugsee instance = Bugsee.GetInstance();
            bool same = instance.IsSupported == supported;
            _ = same;
        }
    }
}
