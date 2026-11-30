using BugseePlugin.Internal.Adapters.Droid;

namespace BugseePlugin.Internal.Facade.ViewHierarchy
{
    /// <summary>Holds the app's provider and wires the managed source into the platform (one hub per facade runtime).</summary>
    internal sealed class ViewHierarchyHub
    {
        public ViewHierarchyHub(INativeViewHierarchy native, IWalkClock? clock = null, ViewTreeLimits? limits = null)
        {
        }

        public IBugseeViewHierarchyProvider? Provider => null;

        public void SetProvider(IBugseeViewHierarchyProvider? provider)
        {
        }

        public bool CaptureNow() => false;
    }
}
