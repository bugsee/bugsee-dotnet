using BugseePlugin.Internal.Facade.Feedback;

namespace BugseePlugin.Internal.Facade.Core
{
    /// <summary>The feedback hub (docs/facade/design-rules.md, "Seams"): the seam is the extension the Bugsee.Feedback package registers.</summary>
    internal sealed partial class FacadeRuntime
    {
        private FeedbackHub? _feedback;

        public FeedbackHub Feedback => Lazy(ref _feedback, () => new FeedbackHub());

        /// <summary>Test seam: uses <paramref name="hub"/> as this runtime's feedback hub.</summary>
        internal FacadeRuntime UseFeedback(FeedbackHub hub)
        {
            _feedback = hub;
            return this;
        }
    }
}
