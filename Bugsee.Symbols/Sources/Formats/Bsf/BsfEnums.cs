using System;


namespace BugseePlugin.Symbols.Formats.Bsf
{
    internal enum BsfPlatformType : byte
    {
        Ios = 1,
        Android = 2,
        Xamarin = 3
    }

    internal enum BsfModuleTargetType : byte
    {
        Ios = 1,
        Android = 2
    }

    internal enum BsfModuleArchitecture : byte
    {
        Arm64 = 1,
        Armv7 = 2,
        Armv7s = 3,
        I386 = 4,
        X64 = 5,
        DotNet = 6
    }
}
