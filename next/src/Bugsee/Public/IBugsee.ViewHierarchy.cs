namespace BugseePlugin
{
    public partial interface IBugsee
    {
        /// <summary>See <see cref="Bugsee.CaptureViewHierarchy"/>.</summary>
        void CaptureViewHierarchy();

        /// <summary>See <see cref="Bugsee.SetViewHierarchyProvider"/>.</summary>
        void SetViewHierarchyProvider(IBugseeViewHierarchyProvider? provider);
    }
}

namespace BugseePlugin.Internal.Facade.Core
{
    internal sealed partial class BugseeInstance
    {
        public void CaptureViewHierarchy() => Bugsee.CaptureViewHierarchy();

        public void SetViewHierarchyProvider(IBugseeViewHierarchyProvider? provider) => Bugsee.SetViewHierarchyProvider(provider);
    }
}
