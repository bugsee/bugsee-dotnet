using System;
using BugseePlugin.Internal.Safety;

namespace BugseePlugin.Internal.Facade.Core
{
    /// <summary>STUB (red commit): no platform detection, no override scope, no neutral notice.</summary>
    internal sealed partial class FacadeRuntime
    {
        private readonly INativeCore _core;

        public FacadeRuntime()
        {
            _core = NeutralNativeCore.Instance;
        }

        public FacadeRuntime(INativeCore core)
        {
            _core = core;
        }

        public static FacadeRuntime Current { get; } = new FacadeRuntime();

        public INativeCore Core => _core;

        public NativePlatform? Platform => null;

        public bool IsSupported => false;

        public static IDisposable Override(FacadeRuntime runtime) => new Scope();

        public void NoteDropped(string member)
        {
        }

        private sealed class Scope : IDisposable
        {
            public void Dispose()
            {
            }
        }
    }
}
