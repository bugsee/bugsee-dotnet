using BugseePlugin.Internal.Facade.ViewHierarchy;

namespace BugseePlugin.Internal.Facade.Core
{
    /// <summary>The view-hierarchy seam and its hub (docs/facade/design-rules.md, "Seams").</summary>
    internal sealed partial class FacadeRuntime
    {
        private INativeViewHierarchy? _viewHierarchy;
        private ViewHierarchyHub? _viewHierarchyHub;

        public INativeViewHierarchy ViewHierarchy => Lazy(ref _viewHierarchy, CreateViewHierarchyOrNeutral);

        /// <summary>The provider slot and the managed-source wiring over <see cref="ViewHierarchy"/>.</summary>
        public ViewHierarchyHub ViewHierarchyHub => Lazy(ref _viewHierarchyHub, () => new ViewHierarchyHub(ViewHierarchy));

        private INativeViewHierarchy CreateViewHierarchyOrNeutral()
        {
            INativeViewHierarchy? native = null;
            CreateViewHierarchyNative(ref native); // implemented on Android and iOS only
            return native ?? NeutralViewHierarchy.Instance;
        }

        partial void CreateViewHierarchyNative(ref INativeViewHierarchy? native);

        /// <summary>Test seam: uses <paramref name="fake"/> as the view-hierarchy seam, with <paramref name="clock"/> as the walk clock.</summary>
        internal FacadeRuntime UseViewHierarchy(INativeViewHierarchy fake, IWalkClock? clock = null)
        {
            _viewHierarchy = fake;
            _viewHierarchyHub = clock == null ? null : new ViewHierarchyHub(fake, clock);
            return this;
        }
    }
}
