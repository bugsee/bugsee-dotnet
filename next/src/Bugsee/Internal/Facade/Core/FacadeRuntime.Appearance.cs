using BugseePlugin.Internal.Facade.Appearance;

namespace BugseePlugin.Internal.Facade.Core
{
    /// <summary>The appearance seam (docs/facade/design-rules.md, "Seams").</summary>
    internal sealed partial class FacadeRuntime
    {
        private INativeAppearance? _appearance;

        public INativeAppearance Appearance => Lazy(ref _appearance, CreateAppearanceOrNeutral);

        private INativeAppearance CreateAppearanceOrNeutral()
        {
            INativeAppearance? native = null;
            CreateAppearanceNative(ref native); // implemented on Android and iOS only
            return native ?? NeutralAppearance.Instance;
        }

        partial void CreateAppearanceNative(ref INativeAppearance? native);

        /// <summary>Test seam: uses <paramref name="fake"/> as the appearance seam.</summary>
        internal FacadeRuntime UseAppearance(INativeAppearance fake)
        {
            _appearance = fake;
            return this;
        }
    }
}
